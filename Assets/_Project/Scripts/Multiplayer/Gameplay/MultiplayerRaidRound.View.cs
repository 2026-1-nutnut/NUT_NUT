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
            var controls = MultiplayerRoomServices.ReadControls?.Invoke() ?? new RaidControls { SelectedSlot = -1 };
            if (!p.Human)
            {
                if (controls.Inventory) { inventoryOpen = !inventoryOpen; heldPlacement = null; }
                if (controls.SelectedSlot >= 0) SendAction((RaidAction)(SelectFirst + controls.SelectedSlot));
                if (inventoryOpen)
                {
                    if (controls.Rotate && heldPlacement.HasValue) rotatePlacement = !rotatePlacement;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    return;
                }
                if (controls.Use || mouse != null && mouse.leftButton.wasPressedThisFrame)
                    SendAction((RaidAction)UseQuick);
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
                var move = controls.Move;
                byte flags = (byte)((controls.JumpHeld ? 1 : 0) | (controls.Sneak ? 2 : 0));
                inputSequence++;
                if (net.IsServer) ApplyInput(net.LocalClientId, epoch, inputSequence, move, yaw, flags, pitch);
                else
                {
                    using var writer = new FastBufferWriter(15, Allocator.Temp);
                    writer.WriteValueSafe(epoch);
                    writer.WriteValueSafe(inputSequence);
                    writer.WriteValueSafe((sbyte)Mathf.RoundToInt(move.x * 127f));
                    writer.WriteValueSafe((sbyte)Mathf.RoundToInt(move.y * 127f));
                    writer.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) * (65535f / 360f)));
                    writer.WriteValueSafe((short)Mathf.RoundToInt(pitch * 100f));
                    writer.WriteValueSafe(flags);
                    Messages.SendNamedMessage(InputMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.UnreliableSequenced);
                }
            }
            if (controls.Interact) SendAction(RaidAction.Use);
            if (keys.vKey.wasPressedThisFrame) SendAction(RaidAction.Pouch);
            if (controls.Jump) SendAction(RaidAction.Jump);
            if (p.Human && mouse != null && mouse.leftButton.wasPressedThisFrame) SendAction(RaidAction.Grab);
        }

        private void SendAction(RaidAction action)
        {
            actionSequence++;
            if (net.IsServer) QueueAction(net.LocalClientId, epoch, actionSequence, action);
            else
            {
                using var writer = new FastBufferWriter(12, Allocator.Temp);
                writer.WriteValueSafe(epoch);
                writer.WriteValueSafe(actionSequence);
                writer.WriteValueSafe((byte)action);
                Messages.SendNamedMessage(ActionMessage, NetworkManager.ServerClientId, writer);
            }
        }

        private void LateUpdate()
        {
            if (net == null || !net.IsListening || outcome != Outcome.Playing ||
                !pawns.TryGetValue(net.LocalClientId, out var p)) return;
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
            Vector3 focus = p.Root.transform.position + Vector3.up * (p.Human ? 1.4f : .32f);
            float cameraYaw = p.Id == net.LocalClientId ? yaw : p.Root.transform.eulerAngles.y;
            Quaternion rotation = Quaternion.Euler(p.Id == net.LocalClientId ? pitch : 16, cameraYaw, 0);
            float distance = p.Human ? 2f : 1.3f;
            Vector3 back = rotation * Vector3.back;
            if (Physics.SphereCast(focus, .055f, back, out var hit, distance, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider != p.Motor) distance = Mathf.Max(.12f, hit.distance - .05f);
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
            if (local.IsSquirrelInside) DrawInventory(local);
            GUILayout.BeginArea(new Rect(16, 16, 350, 230), GUI.skin.box);
            var left = TimeSpan.FromSeconds(Math.Max(0, startAt + 600 - Now));
            GUILayout.Label($"{Label(local)}    {left.Minutes:00}:{left.Seconds:00}    반출 {teamTotal} / {selection.Goal}");
            if (Now < startAt) GUILayout.Label("곧 시작합니다");
            else if (local.Fate == RaidFate.Playing)
            {
                if (local.Human)
                    GUILayout.Label(Now < startAt + 10 ? $"추격 시작까지 {Math.Ceiling(startAt + 10 - Now)}초" : "좌클릭  잡기    E  문 열기");
                else
                {
                    GUILayout.Label($"체력 {local.Lives}/2    소지 {local.Carried}    볼주머니 {local.PouchValue}");
                    GUILayout.Label("I  가방    1–5  퀵슬롯    F  사용    V  볼주머니");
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
