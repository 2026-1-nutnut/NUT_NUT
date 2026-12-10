using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound : MonoBehaviour
    {
        private const string Ready = "NutNut.Raid.Ready", InputMessage = "NutNut.Raid.Input",
            ActionMessage = "NutNut.Raid.Action", State = "NutNut.Raid.State",
            Poses = "NutNut.Raid.Poses", Door = "NutNut.Raid.Door", Swing = "NutNut.Raid.Swing",
            Applied = "NutNut.Raid.Applied", TrapNoise = "NutNut.Raid.TrapNoise";
        private const float BatRange = 1.55f;
        private const double SwingCooldown = .8;
        private enum Outcome : byte { Loading, Playing, SquirrelsWin, HumanWins, Cancelled }
        private readonly Dictionary<ulong, RaidParticipant> pawns = new();
        private readonly Dictionary<ulong, string> readyNames = new();
        private readonly HashSet<ulong> applied = new();
        private readonly HashSet<ulong> sentLayout = new();
        private readonly List<(ulong Sender, uint Epoch, uint Sequence, RaidAction Action, ushort Yaw)> actions = new();
        private readonly List<(ulong Sender, RaidAction Action, ushort Yaw)> pendingActions = new(16);
        private NetworkManager net;
        private MultiplayerRaidLayout layout;
        private MultiplayerWindowPassage windowPassage;
        private MultiplayerRaidArt art;
        private RoomSelection selection;
        private GameObject[] loot;
        private uint taken, epoch;
        private int teamTotal;
        private ulong[] roster;
        private Outcome outcome;
        private bool loadCompleted;
        private bool frontDoorOpened;
        private double startAt, loadingDeadline, nextReady, nextSnapshot;
        private double Now => net.ServerTime.Time;
        private CustomMessagingManager Messages => net.CustomMessagingManager;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var selected = MultiplayerRoomServices.ActiveRound;
            var network = NetworkManager.Singleton;
            if (!selected.HasValue || network == null || !network.IsListening) return;
            if (!MultiplayerMapCatalog.TryResolve(MultiplayerMapCatalog.Load(), selected.Value.MapId,
                    selected.Value.ContentVersion, out var map) || map.ScenePath != scene.path) return;
            var go = new GameObject("Multiplayer raid");
            go.AddComponent<MultiplayerRaidRound>().Initialize(network, scene, selected.Value);
        }

        private void Initialize(NetworkManager network, Scene scene, RoomSelection options)
        {
            net = network;
            selection = options;
            layout = MultiplayerRaidLayout.InScene(scene, selection.MapId);
            windowPassage = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<MultiplayerWindowPassage>(true)).FirstOrDefault();
            art = Resources.Load<MultiplayerRaidArt>("MultiplayerRaidArt");
            Messages.RegisterNamedMessageHandler(State, ReceiveState);
            Messages.RegisterNamedMessageHandler(Poses, ReceivePoses);
            Messages.RegisterNamedMessageHandler(Door, ReceiveDoor);
            Messages.RegisterNamedMessageHandler(Swing, ReceiveSwing);
            Messages.RegisterNamedMessageHandler(TrapNoise, ReceiveTrapNoise);
            if (net.IsServer)
            {
                Messages.RegisterNamedMessageHandler(Ready, ReceiveReady);
                Messages.RegisterNamedMessageHandler(Applied, ReceiveApplied);
                Messages.RegisterNamedMessageHandler(InputMessage, ReceiveInput);
                Messages.RegisterNamedMessageHandler(ActionMessage, ReceiveAction);
                roster = net.ConnectedClientsIds.ToArray();
                if (net.IsHost) readyNames.Add(net.LocalClientId, MultiplayerNickname.Local);
                net.OnClientDisconnectCallback += Disconnected;
                loadCompleted = MultiplayerRoomServices.PendingRoom == null;
                MultiplayerRoomServices.RoundLoaded += ConfirmLoad;
                loadingDeadline = Now + 45;
                epoch = (uint)UnityEngine.Random.Range(1, int.MaxValue);
            }
            if (layout == null || !layout.IsUsable || art == null || art.humanModel == null ||
                art.squirrelModel == null || art.lootModel == null || art.lootItem == null ||
                art.ringModel == null || art.ringItem == null || art.batModel == null ||
                art.snareModel == null || art.stickyTrapModel == null)
            {
                Debug.LogError("멀티플레이 맵의 시작점·출구·전리품, 캐릭터 또는 집주인 장비 에셋이 누락되었습니다.");
                if (net.IsServer) Finish(Outcome.Cancelled);
                return;
            }
            loot = layout.lootSpawns.Select((p, i) => art.CreateLoot(i, p.position, transform)).ToArray();
            InitializeHideBoxes();
            if (net.IsServer)
            {
                Physics.SyncTransforms();
                for (int i = 0; i < loot.Length; i++)
                {
                    if (TryFindClearFeet(layout.lootSpawns[i].position, .13f, .38f, out var feet))
                        loot[i].transform.position = feet + Vector3.up * .035f;
                    else
                    {
                        taken |= 1u << i;
                        loot[i].SetActive(false);
                    }
                }
                var bag = MultiplayerRoomServices.CreateBag?.Invoke();
                if (bag != null)
                    foreach (var i in Enumerable.Range(0, loot.Length).OrderBy(i => i % 5 == 0))
                        if ((taken & (1u << i)) == 0) bag.TryPickup(art.ItemAt(i));
                if (bag == null || bag.Value < selection.Goal) Finish(Outcome.Cancelled);
            }
        }

        // Validate authored anchors against the actual room collision, including furniture.
        internal static bool TryFindClearFeet(Vector3 preferred, float radius, float height, out Vector3 feet)
        {
            for (int ring = 0; ring <= 4; ring++)
            {
                int count = ring == 0 ? 1 : 8;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI / 4;
                    Vector3 p = preferred + ring * .3f * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    if (!Physics.Raycast(p + Vector3.up * .65f, Vector3.down, out var floor, 1.2f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < .76f ||
                        Mathf.Abs(floor.point.y - p.y) > .28f) continue;
                    feet = floor.point + Vector3.up * .035f;
                    if (!Physics.CheckCapsule(feet + Vector3.up * radius, feet + Vector3.up * (height - radius),
                            radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
                }
            }
            feet = default;
            return false;
        }

        private void Update()
        {
            if (net == null || !net.IsListening) return;
            foreach (var pawn in pawns.Values) pawn.UpdateExpulsion(Now);
            if (outcome == Outcome.Loading)
            {
                if (net.IsServer)
                {
                    if (roster.Length < 2 || roster.Length > 4 || Now >= loadingDeadline) Finish(Outcome.Cancelled);
                    else if (loadCompleted && pawns.Count == 0 && roster.All(readyNames.ContainsKey)) PrepareMatch();
                    else if (pawns.Count == roster.Length && roster.All(applied.Contains))
                    {
                        startAt = Now + 1;
                        outcome = Outcome.Playing;
                        PublishState();
                    }
                }
                else if (Now >= nextReady)
                {
                    nextReady = Now + .5;
                    string nickname = MultiplayerNickname.Local;
                    using var writer = new FastBufferWriter(sizeof(byte) + FastBufferWriter.GetWriteSize(nickname), Allocator.Temp);
                    writer.WriteValueSafe(loot != null);
                    writer.WriteValueSafe(nickname);
                    Messages.SendNamedMessage(Ready, NetworkManager.ServerClientId, writer);
                }
                return;
            }
            if (outcome != Outcome.Playing) return;
            if (!net.IsServer) ExpireStickyTrap(Now);
            if (net.IsServer && Now >= startAt + 600) { TimeOutRound(); return; }
            ReadLocalInput();
            if (!net.IsServer) SmoothReplicas();
            else if (Now >= nextSnapshot)
            {
                nextSnapshot = Now + 1d / 15;
                SendPoses();
            }
        }

        private void FixedUpdate()
        {
            if (net == null || !net.IsServer || outcome != Outcome.Playing || Now < startAt) return;
            if (Now >= startAt + 600) { TimeOutRound(); return; }
            if (ExpireStickyTrap(Now)) PublishState();
            // Keep one player's actions in arrival order. Resolve the hunter before a
            // squirrel can pick up loot or complete an exit on the same physics step.
            for (int priority = 0; priority < 2; priority++)
                foreach (var request in actions)
                    if (pawns.TryGetValue(request.Sender, out var actor) && actor.Human == (priority == 0))
                        ApplyAction(request.Sender, request.Epoch, request.Sequence, request.Action, request.Yaw);
            actions.Clear();
            if (outcome != Outcome.Playing) return;
            foreach (var command in pendingActions)
                ResolveAction(command.Sender, command.Action, command.Yaw);
            pendingActions.Clear();
            if (outcome != Outcome.Playing) return;
            foreach (var p in pawns.Values)
            {
                if (p.KnockedBack)
                {
                    if (Now >= p.KnockbackEnds) SettleKnockback(p);
                    if (outcome != Outcome.Playing) return;
                    continue;
                }
                var previous = p.Root.transform.position;
                if (!IsHidden(p.Id))
                {
                    if (p.IsSquirrelInside) TryTriggerSnare(p, Now);
                    bool onStickyTrap = p.IsSquirrelInside && IsStandingOnTrap(p, stickyTrap);
                    p.Move(Now, !p.Human || Now >= startAt + 10, Time.fixedDeltaTime, onStickyTrap);
                    if (p.IsSquirrelInside) TryTriggerSnare(p, Now);
                }
                if (!p.Human && p.Fate == RaidFate.Playing && frontDoorOpened && p.VaultEnds == 0 &&
                    MultiplayerRoomServices.CanCrossFrontDoor?.Invoke() != false &&
                    CrossedDoorway(layout.frontDoor, previous, p.Root.transform.position))
                {
                    BankAndExit(p);
                    continue;
                }
                if (p.Fate == RaidFate.Playing && p.VaultEnds > 0)
                {
                    float phase = Mathf.Clamp01(1f - (float)(p.VaultEnds - Now) / .55f);
                    p.Root.transform.position = Vector3.Lerp(p.VaultStart, p.VaultTarget, phase) +
                        Vector3.up * (Mathf.Sin(Mathf.PI * phase) * (p.VaultWindow ? .5f : .1f));
                    if (phase < 1) continue;
                    p.VaultEnds = 0;
                    if (p.VaultWindow && windowPassage != null && !windowPassage.CrossedOutward(p.VaultStart, p.VaultTarget))
                    {
                        p.Root.transform.position = p.VaultStart;
                        p.Motor.enabled = true;
                        continue;
                    }
                    BankAndExit(p);
                }
            }
        }

        private void PrepareMatch()
        {
            var random = new System.Random((int)epoch);
            var players = roster.OrderBy(_ => random.Next()).ToArray();
            var skins = new byte[] { 1, 2, 3 }.OrderBy(_ => random.Next()).ToArray();
            for (int i = 0; i < players.Length; i++)
            {
                var spawn = i == 0 ? layout.humanSpawn : layout.squirrelSpawns[i - 1];
                if (!TryFindClearFeet(spawn.position, i == 0 ? .23f : .105f, i == 0 ? 1.68f : .36f, out var feet))
                {
                    Finish(Outcome.Cancelled);
                    return;
                }
                var pawn = new RaidParticipant(players[i], i == 0 ? (byte)0 : skins[i - 1],
                    feet, transform, true, art, readyNames[players[i]]);
                if (!pawn.Human) pawn.Bag = MultiplayerRoomServices.CreateBag();
                pawns.Add(pawn.Id, pawn);
            }
            if (net.IsHost) applied.Add(net.LocalClientId);
            PublishState();
        }

        private void ConfirmLoad(IRoomConnection room, RoomSelection selected)
        {
            if (selection.Equals(selected)) loadCompleted = true;
        }

        private void ReceiveReady(ulong sender, FastBufferReader reader)
        {
            if (!net.IsServer || !roster.Contains(sender) || !reader.TryBeginRead(1)) return;
            reader.ReadValueSafe(out bool valid);
            if (outcome != Outcome.Loading) { SendState(sender); return; }
            if (!valid) { Finish(Outcome.Cancelled); return; }
            if (readyNames.ContainsKey(sender) || !reader.TryBeginRead(sizeof(uint))) return;
            // NGO strings start with a UTF-16 code-unit count. Bound the peer's input
            // before decoding it, and bind the first accepted name to the actual sender.
            int start = reader.Position;
            reader.ReadValueSafe(out uint length);
            if (length == 0 || length > MultiplayerNickname.MaxLength ||
                reader.Length - reader.Position != length * sizeof(char)) return;
            reader.Seek(start);
            reader.ReadValueSafe(out string rawName);
            string name = MultiplayerNickname.Normalize(rawName);
            if (name.Length != 0) readyNames.Add(sender, name);
        }

        private void ReceiveApplied(ulong sender, FastBufferReader data)
        {
            if (!net.IsServer || outcome != Outcome.Loading || !pawns.ContainsKey(sender) || !data.TryBeginRead(4)) return;
            data.ReadValueSafe(out uint generation);
            if (generation == epoch) applied.Add(sender);
        }

        private bool CanPlay(ulong sender, uint generation, out RaidParticipant pawn)
        {
            return pawns.TryGetValue(sender, out pawn) && net.IsServer && generation == epoch &&
                outcome == Outcome.Playing && pawn.Fate == RaidFate.Playing && Now >= startAt &&
                Now < startAt + 600 && (!pawn.Human || Now >= startAt + 10);
        }

        private void ReceiveInput(ulong sender, FastBufferReader reader)
        {
            if (reader.Length - reader.Position != 15 || !reader.TryBeginRead(15)) return;
            reader.ReadValueSafe(out uint generation);
            reader.ReadValueSafe(out uint sequence);
            reader.ReadValueSafe(out sbyte x);
            reader.ReadValueSafe(out sbyte y);
            reader.ReadValueSafe(out ushort yaw);
            reader.ReadValueSafe(out short pitch);
            reader.ReadValueSafe(out byte flags);
            if (x == sbyte.MinValue || y == sbyte.MinValue || pitch < -4500 || pitch > 7200 || flags != 0) return;
            ApplyInput(sender, generation, sequence, new Vector2(x, y) / 127f, yaw * (360f / 65535f));
        }

        private void ApplyInput(ulong sender, uint generation, uint sequence, Vector2 direction, float angle)
        {
            if (!CanPlay(sender, generation, out var pawn) || pawn.KnockedBack || IsHidden(sender) || sequence <= pawn.InputSequence ||
                !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(angle)) return;
            pawn.InputSequence = sequence;
            pawn.Input = Vector2.ClampMagnitude(direction, 1);
            pawn.Yaw = Mathf.Repeat(angle, 360);
            pawn.LastInputTime = Now;
        }

        private void ReceiveAction(ulong sender, FastBufferReader reader)
        {
            if (!reader.TryBeginRead(9)) return;
            reader.ReadValueSafe(out uint generation);
            reader.ReadValueSafe(out uint sequence);
            reader.ReadValueSafe(out byte action);
            ushort yaw = 0;
            if (action == (byte)RaidAction.UseEquipment)
            {
                if (!reader.TryBeginRead(sizeof(ushort))) return;
                reader.ReadValueSafe(out yaw);
            }
            if (reader.Position == reader.Length) QueueAction(sender, generation, sequence, (RaidAction)action, yaw);
        }

        private void QueueAction(ulong sender, uint generation, uint sequence, RaidAction action, ushort yaw)
        {
            if (!CanPlay(sender, generation, out var pawn) || sequence <= pawn.ActionSequence ||
                action > RaidAction.SelectStickyTrap || actions.Count(a => a.Sender == sender) >= 8) return;
            actions.Add((sender, generation, sequence, action, yaw));
        }

        private void ApplyAction(ulong sender, uint generation, uint sequence, RaidAction action, ushort yaw)
        {
            if (!CanPlay(sender, generation, out var p) || sequence <= p.ActionSequence) return;
            p.ActionSequence = sequence;
            if (pendingActions.Count < 32)
                pendingActions.Add((sender, action, yaw));
        }

        private void ResolveAction(ulong sender, RaidAction action, ushort yaw)
        {
            if (!CanPlay(sender, epoch, out var p)) return;
            if (p.KnockedBack || p.VaultEnds > 0 || Now < p.SnaredUntil || IsHidden(sender) && action != RaidAction.Use) return;
            switch (action)
            {
                case RaidAction.Jump:
                    if (!p.Human && p.Motor.isGrounded) p.Vertical = 4.6f;
                    break;
                case RaidAction.UseEquipment:
                    if (p.Human) UseEquipment(p, yaw * (360f / 65535f));
                    break;
                case RaidAction.SelectBat:
                case RaidAction.SelectSnare:
                case RaidAction.SelectStickyTrap:
                    if (p.Human) SelectEquipment(p, (RaidEquipment)(action - RaidAction.SelectBat));
                    break;
                case RaidAction.Use:
                    if (Now < p.NextUse) break;
                    p.NextUse = Now + .25;
                    Interact(p);
                    break;
                case RaidAction.Pouch:
                    if (p.Bag != null && Now >= p.NextUse && p.Bag.TogglePouch())
                    {
                        p.NextUse = Now + .25;
                        p.PouchValue = p.Bag.PouchValue;
                        PublishState();
                    }
                    break;
            }
        }

        private static bool HasLineOfSight(RaidParticipant p, Vector3 target)
        {
            Vector3 eyes = p.Root.transform.position + Vector3.up * (p.Human ? 1.12f : .2f);
            var delta = target - eyes;
            foreach (var hit in Physics.RaycastAll(eyes, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider != p.Motor) return false;
            return true;
        }

        internal static bool IsInBatArc(Vector3 forward, Vector3 offset)
        {
            offset.y = 0f;
            float distanceSquared = offset.sqrMagnitude;
            return distanceSquared <= BatRange * BatRange &&
                Vector3.Dot(forward, offset) >= Mathf.Sqrt(distanceSquared) * (1f / Mathf.Sqrt(2f));
        }

        internal static bool IsBatPathBlocked(Vector3 humanFeet, Vector3 squirrelFeet)
        {
            Vector3 delta = squirrelFeet - humanFeet;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= .0001f) return false;

            // Check both ends at their own height so a floor between storeys is not a wall.
            Vector3 direction = delta / distance;
            return HasBatBarrier(humanFeet + Vector3.up * 1.12f, direction, distance) ||
                HasBatBarrier(squirrelFeet + Vector3.up * .18f, -direction, distance);
        }

        private static bool HasBatBarrier(Vector3 origin, Vector3 direction, float distance)
        {
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                for (Transform part = hit.collider.transform; part != null; part = part.parent)
                {
                    if (part.name is "Floor" or "Ceilings" or "Stair") break;
                    if (part.name is "Wall" or "Walls" or "Struct" or "Stairwell Enclosure" or "Doors" or
                        "Ground envelope" or "Upper envelope" or "Front Door Hinge") return true;
                }
            }
            return false;
        }

        private void SwingBat(RaidParticipant human, float attackYaw)
        {
            double now = Now;
            human.NextSwing = now + SwingCooldown;
            human.ShowSwing();
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(epoch);
            writer.WriteValueSafe(human.Id);
            Broadcast(Swing, writer);
            Vector3 forward = Quaternion.Euler(0f, attackYaw, 0f) * Vector3.forward;
            Vector3 origin = human.Root.transform.position;
            Physics.SyncTransforms();
            bool hit = false;
            foreach (var victim in pawns.Values)
            {
                if (!victim.IsSquirrelInside || victim.KnockedBack || victim.ImmuneUntil > now || IsHidden(victim.Id)) continue;
                Vector3 target = victim.Root.transform.position;
                Vector3 offset = target - origin;
                if (!IsInBatArc(forward, offset) || IsBatPathBlocked(origin, target)) continue;
                offset.y = 0f;
                victim.Lives--;
                victim.BeginKnockback(offset.sqrMagnitude > .0001f ? offset.normalized : forward, now);
                hit = true;
            }
            if (hit) PublishState();
        }

        private void SettleKnockback(RaidParticipant victim)
        {
            if (victim.Lives > 0)
            {
                if (victim.TryRecoverKnockback(Now)) PublishState();
                return;
            }
            victim.Carried = victim.PouchValue = 0;
            victim.Bag = null;
            victim.Expel(victim.Root.transform.position, layout.frontDoor, Now);
            AfterParticipantChange();
        }

        private void Interact(RaidParticipant p)
        {
            if (TryUseHideBox(p)) return;
            Vector3 feet = p.Root.transform.position;
            string openedDoor = MultiplayerRoomServices.TryOpenDoor?.Invoke(feet);
            if (!string.IsNullOrEmpty(openedDoor))
            {
                using var door = new FastBufferWriter(sizeof(uint) + FastBufferWriter.GetWriteSize(openedDoor), Allocator.Temp);
                door.WriteValueSafe(epoch);
                door.WriteValueSafe(openedDoor);
                Broadcast(Door, door);
            }
            var threshold = layout.frontDoor.InverseTransformPoint(feet);
            if (Mathf.Abs(threshold.x) <= .72f && Mathf.Abs(threshold.z) <= 1.25f && Mathf.Abs(threshold.y) <= .65f)
                frontDoorOpened = true;
            if (windowPassage != null && windowPassage.CanUse(feet, p.Motor))
            {
                if (!windowPassage.IsOpen) { windowPassage.SetOpen(true); PublishState(); }
                else if (!p.Human) BeginVault(p, windowPassage.OutsideLanding, true);
                return;
            }
            if (p.Human) return;
            if (windowPassage == null && TryVault(p, layout.window)) return;
            int nearest = -1;
            float distance = 1.15f * 1.15f;
            for (int i = 0; i < loot.Length; i++)
            {
                if ((taken & (1u << i)) != 0) continue;
                Vector3 item = loot[i].transform.position + Vector3.up * .12f;
                float d = (item - feet).sqrMagnitude;
                if (d >= distance || !HasLineOfSight(p, item)) continue;
                nearest = i;
                distance = d;
            }
            if (nearest < 0 || !p.Bag.TryPickup(art.ItemAt(nearest))) return;
            taken |= 1u << nearest;
            loot[nearest].SetActive(false);
            p.Carried = p.Bag.Value;
            PublishState();
        }

        private static bool CrossedDoorway(Transform doorway, Vector3 previous, Vector3 current)
        {
            var from = doorway.InverseTransformPoint(previous);
            var to = doorway.InverseTransformPoint(current);
            if (from.z > 0 || to.z <= 0) return false;
            var onPlane = Vector3.Lerp(from, to, -from.z / (to.z - from.z));
            return Mathf.Abs(onPlane.x) <= .55f && onPlane.y >= -.25f && onPlane.y < 1.9f;
        }

        private void BankAndExit(RaidParticipant p)
        {
            if (outcome != Outcome.Playing || !p.IsSquirrelInside) return;
            p.Banked = p.Bag.Value;
            p.Bag = null;
            p.Carried = p.PouchValue = 0;
            p.SetFate(RaidFate.Escaped);
            AfterParticipantChange();
        }

        private bool TryVault(RaidParticipant p, Transform exit)
        {
            Vector3 side = exit.InverseTransformPoint(p.Root.transform.position);
            if (Mathf.Abs(side.x) > .58f || side.z < -.72f || side.z > 0 || Mathf.Abs(side.y) > .55f) return false;
            BeginVault(p, exit.position + exit.forward * .9f, exit == layout.window);
            return true;
        }

        private void BeginVault(RaidParticipant p, Vector3 target, bool window)
        {
            p.VaultStart = p.Root.transform.position;
            p.VaultTarget = target;
            p.VaultEnds = Now + .55;
            p.VaultWindow = window;
            p.Motor.enabled = false;
        }

        private void AfterParticipantChange()
        {
            var standings = RaidStandings.From(pawns.Values);
            teamTotal = standings.ExtractedValue;
            if (standings.SquirrelsInside == 0)
                Finish(teamTotal >= selection.Goal ? Outcome.SquirrelsWin : Outcome.HumanWins);
            else PublishState();
        }

        private void Disconnected(ulong id)
        {
            if (net == null || !net.IsListening || net.ShutdownInProgress) return;
            if (outcome == Outcome.Loading) { Finish(Outcome.Cancelled); return; }
            if (outcome != Outcome.Playing || !pawns.TryGetValue(id, out var pawn)) return;
            ReleaseHideBox(id);
            if (pawn.Human) { Finish(Outcome.Cancelled); return; }
            if (pawn.Fate == RaidFate.Playing)
            {
                pawn.Carried = pawn.PouchValue = 0;
                pawn.Bag = null;
                pawn.SetFate(RaidFate.Left);
            }
            AfterParticipantChange();
        }

        private void TimeOutRound()
        {
            foreach (var pawn in pawns.Values)
            {
                if (!pawn.IsSquirrelInside) continue;
                ReleaseHideBox(pawn.Id);
                pawn.Carried = pawn.PouchValue = 0;
                pawn.Bag = null;
                pawn.SetFate(RaidFate.TimedOut);
            }
            AfterParticipantChange();
        }
        private void Finish(Outcome result)
        {
            outcome = result;
            SetTrap(ref snare, RaidEquipment.Snare, null, 0);
            SetTrap(ref stickyTrap, RaidEquipment.StickyTrap, null, 0);
            PublishState();
        }

        private void OnDestroy()
        {
            if (raidSkin != null) Destroy(raidSkin);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (net == null) return;
            net.OnClientDisconnectCallback -= Disconnected;
            MultiplayerRoomServices.RoundLoaded -= ConfirmLoad;
            if (net.CustomMessagingManager == null) return;
            foreach (string name in new[] { Ready, Applied, InputMessage, ActionMessage, State, Poses, Door, Swing, TrapNoise })
                net.CustomMessagingManager.UnregisterNamedMessageHandler(name);
        }
    }
}
