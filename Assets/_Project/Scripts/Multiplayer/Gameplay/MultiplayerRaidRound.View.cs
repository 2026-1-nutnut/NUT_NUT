using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private double nextInput;
        private uint inputSequence, actionSequence;
        private float yaw, pitch = 18;
        private ulong? watched;
        private Camera raidCamera;
        private GUISkin raidSkin;
        private bool returning;
        private string returnError;

        private void ReadLocalInput()
        {
            if (!pawns.TryGetValue(net.LocalClientId, out var p)) return;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || MultiplayerRoomServices.LocalInputBlocked?.Invoke() == true) return;
            if (p.Fate != RaidFate.Playing)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (keys.tabKey.wasPressedThisFrame) NextTarget();
                return;
            }
            if (keys.escapeKey.wasPressedThisFrame) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                yaw = Mathf.Repeat(yaw + look.x * .12f, 360);
                pitch = Mathf.Clamp(pitch - look.y * .1f, -45, 72);
            }
            if (Now >= nextInput)
            {
                nextInput = Now + 1d / 30;
                var move = new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
                    (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
                inputSequence++;
                if (net.IsServer) ApplyInput(net.LocalClientId, epoch, inputSequence, move, yaw);
                else
                {
                    using var writer = new FastBufferWriter(15, Allocator.Temp);
                    writer.WriteValueSafe(epoch);
                    writer.WriteValueSafe(inputSequence);
                    writer.WriteValueSafe((sbyte)Mathf.RoundToInt(move.x * 127f));
                    writer.WriteValueSafe((sbyte)Mathf.RoundToInt(move.y * 127f));
                    writer.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) * (65535f / 360f)));
                    writer.WriteValueSafe((short)Mathf.RoundToInt(pitch * 100f));
                    writer.WriteValueSafe((byte)0); // reserved continuous input flags in v1
                    Messages.SendNamedMessage(InputMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.UnreliableSequenced);
                }
            }
            if (keys.eKey.wasPressedThisFrame) SendAction(RaidAction.Use);
            if (p.Human)
            {
                if (keys.digit1Key.wasPressedThisFrame) SendAction(RaidAction.SelectBat);
                if (keys.digit2Key.wasPressedThisFrame) SendAction(RaidAction.SelectSnare);
                if (keys.digit3Key.wasPressedThisFrame) SendAction(RaidAction.SelectStickyTrap);
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) SendAction(RaidAction.UseEquipment);
            }
            else
            {
                if (keys.vKey.wasPressedThisFrame) SendAction(RaidAction.Pouch);
                if (keys.spaceKey.wasPressedThisFrame) SendAction(RaidAction.Jump);
            }
        }

        private void SendAction(RaidAction action)
        {
            actionSequence++;
            ushort aimYaw = action == RaidAction.UseEquipment
                ? (ushort)Mathf.RoundToInt(yaw * (65535f / 360f)) : (ushort)0;
            if (net.IsServer) QueueAction(net.LocalClientId, epoch, actionSequence, action, aimYaw);
            else
            {
                using var writer = new FastBufferWriter(11, Allocator.Temp);
                writer.WriteValueSafe(epoch);
                writer.WriteValueSafe(actionSequence);
                writer.WriteValueSafe((byte)action);
                if (action == RaidAction.UseEquipment) writer.WriteValueSafe(aimYaw);
                Messages.SendNamedMessage(ActionMessage, NetworkManager.ServerClientId, writer);
            }
        }

        private void LateUpdate()
        {
            if (net == null || !net.IsListening || !pawns.TryGetValue(net.LocalClientId, out var p)) return;
            foreach (var pawn in pawns.Values) pawn.UpdateBat();
            if (outcome != Outcome.Playing)
            {
                if (p.Human) p.SetFirstPersonView(null);
                return;
            }
            if (p.Fate != RaidFate.Playing && !p.ShowingExpulsion)
            {
                p = PickSpectatorTarget(pawns.Values, watched);
                if (p == null) return;
                watched = p.Id;
            }
            if (raidCamera == null)
            {
                raidCamera = Camera.main;
                if (raidCamera == null) raidCamera = new GameObject("Multiplayer camera").AddComponent<Camera>();
                raidCamera.nearClipPlane = .035f;
            }
            if (p.Human && p.Id == net.LocalClientId)
            {
                Vector3 eyes = p.Root.transform.position + Vector3.up * 1.56f;
                raidCamera.transform.SetPositionAndRotation(eyes, Quaternion.Euler(pitch, yaw, 0f));
                p.SetFirstPersonView(raidCamera.transform);
                return;
            }
            Vector3 focus = p.Root.transform.position + Vector3.up * (p.Human ? 1.4f : .32f);
            float cameraYaw = p.Id == net.LocalClientId ? yaw : p.Root.transform.eulerAngles.y;
            Quaternion rotation = Quaternion.Euler(p.Id == net.LocalClientId ? pitch : 16, cameraYaw, 0);
            float distance = p.Human ? 2f : 1.3f;
            Vector3 back = rotation * Vector3.back;
            if (Physics.SphereCast(focus, .055f, back, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) &&
                !p.OwnsCollider(hit.collider)) distance = Mathf.Max(.12f, hit.distance - .05f);
            raidCamera.transform.SetPositionAndRotation(focus + back * distance, rotation);
        }

        internal static RaidParticipant PickSpectatorTarget(IEnumerable<RaidParticipant> players, ulong? preferred)
        {
            RaidParticipant fallback = null;
            foreach (var player in players)
            {
                if (player.Fate != RaidFate.Playing) continue;
                if (player.Id == preferred) return player;
                if (fallback == null || (fallback.Human && player.IsSquirrelInside)) fallback = player;
            }
            return fallback;
        }

        private void NextTarget()
        {
            var alive = pawns.Values.Where(p => p.Fate == RaidFate.Playing).OrderBy(p => p.Id).ToArray();
            if (alive.Length == 0) return;
            int index = Array.FindIndex(alive, p => p.Id == watched);
            watched = alive[(index + 1) % alive.Length].Id;
        }

        private string Label(RaidParticipant p) => p.Human ? "집주인" : new[] { "", "다람쥐 · 갈색", "다람쥐 · 자주색", "다람쥐 · 남색" }[p.Skin];

        private async void BackToRoom()
        {
            if (returning || MultiplayerRoomServices.ReturnToLobby == null) return;
            returning = true;
            try { await MultiplayerRoomServices.ReturnToLobby(); }
            catch (Exception ex) { returning = false; returnError = ex.Message; }
        }

        private void OnGUI()
        {
            if (net == null || !net.IsListening || MultiplayerRoomServices.LocalInputBlocked?.Invoke() == true) return;
            if (raidSkin == null)
            {
                raidSkin = Instantiate(GUI.skin);
                var font = Resources.Load<Font>("Paperlogy-5Medium");
                if (font != null) raidSkin.font = font;
            }
            var previousSkin = GUI.skin;
            GUI.skin = raidSkin;
            try { DrawRaidHud(); }
            finally { GUI.skin = previousSkin; }
        }

        private void DrawRaidHud()
        {
            if (outcome == Outcome.Loading)
            {
                GUI.Box(new Rect(16, 16, 290, 40), "참가자가 맵을 준비하고 있습니다…");
                return;
            }
            if (outcome != Outcome.Playing)
            {
                DrawResults();
                return;
            }
            if (!pawns.TryGetValue(net.LocalClientId, out var local)) return;
            GUILayout.BeginArea(new Rect(16, 16, 350, 230), GUI.skin.box);
            var left = TimeSpan.FromSeconds(Math.Max(0, startAt + 600 - Now));
            GUILayout.Label($"{Label(local)}    {left.Minutes:00}:{left.Seconds:00}    반출 {teamTotal} / {selection.Goal}");
            if (Now < startAt) GUILayout.Label("곧 시작합니다");
            else if (local.Fate == RaidFate.Playing)
            {
                if (local.Human)
                    GUILayout.Label(Now < startAt + 10 ? $"추격 시작까지 {Math.Ceiling(startAt + 10 - Now)}초" : "E  문 열기");
                else
                {
                    GUILayout.Label($"체력 {local.Lives}/2    소지 {local.Carried}    볼주머니 {local.PouchValue}");
                    GUILayout.Label("E  줍기·문·탈출    V  볼주머니 이동    Space  점프");
                }
            }
            else
            {
                GUILayout.Label(local.Fate == RaidFate.Escaped ? $"탈출 성공  +{local.Banked}" : "집 밖으로 추방되었습니다");
                int inside = RaidStandings.From(pawns.Values).SquirrelsInside;
                GUILayout.Label($"집 안에 남은 다람쥐 {inside}마리    Tab  관전 전환");
                foreach (var candidate in pawns.Values.Where(p => p.Fate == RaidFate.Playing))
                {
                    var label = Label(candidate);
                    if (GUILayout.Button(watched == candidate.Id ? $"{label} (관전 중)" : label)) watched = candidate.Id;
                }
            }
            GUILayout.EndArea();
            if (local.Human && local.Fate == RaidFate.Playing) DrawEquipmentHud(local);
        }

        private void DrawEquipmentHud(RaidParticipant owner)
        {
            float width = Mathf.Min(468f, Screen.width - 16f);
            GUILayout.BeginArea(new Rect((Screen.width - width) / 2, Screen.height - 102f, width, 86f), GUI.skin.box);
            GUILayout.Label(owner.Equipment == RaidEquipment.Bat ? "좌클릭  방망이 휘두르기" : "좌클릭  앞쪽 바닥에 설치");
            GUILayout.BeginHorizontal();
            DrawEquipmentSlot(art.batIcon, "1  방망이", owner.Equipment == RaidEquipment.Bat, true);
            DrawEquipmentSlot(art.snareIcon, $"2  덫  {(owner.HasSnare ? 1 : 0)}", owner.Equipment == RaidEquipment.Snare, owner.HasSnare);
            DrawEquipmentSlot(art.stickyTrapIcon, $"3  끈끈이 덫  {(owner.HasStickyTrap ? 1 : 0)}",
                owner.Equipment == RaidEquipment.StickyTrap, owner.HasStickyTrap);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static void DrawEquipmentSlot(Texture2D icon, string label, bool selected, bool available)
        {
            var rect = GUILayoutUtility.GetRect(0f, 44f, GUILayout.ExpandWidth(true));
            var color = GUI.color;
            if (selected) GUI.color = new Color(1f, .82f, .53f);
            GUI.Box(rect, GUIContent.none, selected ? GUI.skin.button : GUI.skin.box);
            GUI.color = available ? color : new Color(color.r, color.g, color.b, color.a * .45f);
            if (icon != null) GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 3f, 38f, 38f), icon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(rect.x + 46f, rect.y, rect.width - 46f, rect.height), label);
            GUI.color = color;
        }

        private void DrawResults()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            float width = Mathf.Min(580f, Screen.width - 16f);
            float height = Mathf.Min(280f, Screen.height - 16f);
            GUILayout.BeginArea(new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height), GUI.skin.box);
            string title = outcome == Outcome.SquirrelsWin ? "다람쥐 승리" : outcome == Outcome.HumanWins ? "집주인 승리" : "경기 무효";
            GUILayout.Label(title);
            GUILayout.Label($"팀 반출액  {teamTotal:N0} / {selection.Goal:N0}");
            GUILayout.Space(6);
            DrawResultRow("닉네임", "역할 · 결과", "반출 기여점수", width);
            foreach (var player in RaidStandings.ResultPlayers(pawns.Values))
            {
                string name = player.Id == net.LocalClientId ? $"{player.Nickname} (나)" : player.Nickname;
                string role = Label(player);
                string status = player.Fate switch
                {
                    RaidFate.Escaped => "탈출", RaidFate.Expelled => "추방", RaidFate.TimedOut => "시간 종료",
                    RaidFate.Left => "연결 종료", _ => null
                };
                DrawResultRow(name, status == null ? role : $"{role} · {status}", $"{player.ExtractedValue:N0}점", width);
            }
            GUILayout.Space(6);
            if (net.IsHost && GUILayout.Button(returning ? "돌아가는 중…" : "대기실로")) BackToRoom();
            if (!net.IsHost) GUILayout.Label("방장이 대기실로 돌아가면 함께 이동합니다.");
            if (!string.IsNullOrEmpty(returnError)) GUILayout.Label(returnError);
            GUILayout.EndArea();
        }

        private static void DrawResultRow(string name, string role, string score, float width)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(width * .46f));
            GUILayout.Label(role, GUILayout.Width(width * .32f));
            GUILayout.Label(score);
            GUILayout.EndHorizontal();
        }
    }
}
