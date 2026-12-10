using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NutNut.Multiplayer
{
    public sealed class MultiplayerRoomScreen : MonoBehaviour
    {
        private static MultiplayerRoomScreen visible;
        private static readonly Color Paper = new Color32(248, 239, 216, 255);
        private static readonly Color Ink = new Color32(60, 48, 35, 255);
        private static readonly Color Forest = new Color32(47, 82, 56, 255);
        private static readonly Color Dim = new Color32(171, 162, 144, 255);
        private IReadOnlyList<MultiplayerMapDefinition> maps;
        private IRoomConnection room;
        private Action onClose;
        private GameObject previousSelection;
        private int mapIndex;
        private int draftGoal = 500;
        private bool pending;
        private bool previouslyOpen;
        private string notice;
        private Font font;
        private RectTransform card, entry, lobby;
        private Text heading, status, mapName, goalText, codeText, rosterText, leaveLabel;
        private InputField nicknameInput, codeInput;
        private Button previousMap, nextMap, lowerGoal, raiseGoal, create, join, copy, start, leave;

        public static bool IsVisible => visible != null;
        public static IRoomConnection ActiveConnection => visible == null ? null : visible.room;

        // Called by the match coordinator on each peer before leaving the lobby scene.
        public static IRoomConnection TakeConnectionForRound()
        {
            if (visible == null || visible.room == null) return null;
            var connection = visible.room;
            connection.Changed -= visible.Refresh;
            visible.room = null;
            return connection;
        }

        public static void Open(Action onClose)
        {
            if (visible != null || MultiplayerRoomServices.Create == null) return;
            var root = new GameObject("Multiplayer Room", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            visible = root.AddComponent<MultiplayerRoomScreen>();
            visible.onClose = onClose;
            visible.previousSelection = EventSystem.current?.currentSelectedGameObject;
            visible.Build();
            try
            {
                visible.maps = MultiplayerMapCatalog.Load();
                visible.room = MultiplayerRoomServices.PendingRoom ?? MultiplayerRoomServices.Create?.Invoke();
                if (visible.room != null && ReferenceEquals(visible.room, MultiplayerRoomServices.PendingRoom))
                    MultiplayerRoomServices.PendingRoom = null;
                if (visible.room != null) visible.room.Changed += visible.Refresh;
            }
            catch (Exception error)
            {
                visible.notice = error.Message;
            }
            visible.Refresh();
            EventSystem.current?.SetSelectedGameObject(
                visible.create.interactable ? visible.create.gameObject : visible.leave.gameObject);
        }

        private void Build()
        {
            font = Resources.Load<Font>("Paperlogy-5Medium");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 19000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 740);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shade = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            shade.color = new Color32(26, 24, 18, 210);

            card = Rect("Room Panel", transform, 0, 0, 660, 580);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one * 0.5f;
            card.anchoredPosition = Vector2.zero;
            card.gameObject.AddComponent<Image>().color = Paper;
            heading = Label(card, "멀티 플레이", 40, 27, 580, 52, 36);

            Label(card, "플레이할 맵", 40, 102, 155, 42, 20);
            previousMap = MakeButton(card, "이전 맵", 207, 102, 92, 42, () => ChangeMap(-1));
            mapName = Label(card, "", 304, 102, 220, 42, 22, true);
            nextMap = MakeButton(card, "다음 맵", 528, 102, 92, 42, () => ChangeMap(1));
            Label(card, "목표 금액", 40, 166, 155, 42, 20);
            lowerGoal = MakeButton(card, "−100", 207, 166, 92, 42, () => ChangeGoal(-100));
            goalText = Label(card, "", 304, 166, 220, 42, 22, true);
            raiseGoal = MakeButton(card, "+100", 528, 166, 92, 42, () => ChangeGoal(100));

            entry = Rect("Join or create", card, 40, 232, 580, 176);
            Label(entry, "닉네임", 0, 0, 155, 44, 20);
            nicknameInput = MakeInput(entry, "Nickname", "닉네임 입력", 167, 0, 413, 44, MultiplayerNickname.MaxLength);
            nicknameInput.SetTextWithoutNotify(MultiplayerNickname.Local);
            create = MakeButton(entry, "방 만들기", 0, 58, 580, 50, () =>
                Run(() => EnterRoomAsync(true), "방을 만드는 중…"));
            codeInput = MakeInput(entry, "Session Code", "참가 코드 입력", 0, 122, 384, 50, 32);
            join = MakeButton(entry, "코드로 참가", 400, 122, 180, 50, () =>
                Run(() => EnterRoomAsync(false), "방에 참가하는 중…"));

            lobby = Rect("Lobby", card, 40, 224, 580, 184);
            codeText = Label(lobby, "", 0, 0, 384, 42, 22);
            copy = MakeButton(lobby, "코드 복사", 400, 0, 180, 42, () =>
            {
                GUIUtility.systemCopyBuffer = room.Code;
                notice = "참가 코드를 복사했습니다.";
                Refresh();
            });
            rosterText = Label(lobby, "", 0, 46, 580, 78, 18);
            rosterText.resizeTextForBestFit = true;
            rosterText.resizeTextMinSize = 14;
            rosterText.resizeTextMaxSize = 18;
            start = MakeButton(lobby, "게임 시작", 0, 130, 580, 54, () =>
                Run(StartRoundAsync, "선택한 맵으로 시작하는 중…"));

            status = Label(card, "", 40, 415, 580, 73, 18);
            status.verticalOverflow = VerticalWrapMode.Truncate;
            leave = MakeButton(card, "뒤로", 40, 504, 128, 44, () => Run(CloseAsync, "닫는 중…"));
            leaveLabel = leave.GetComponentInChildren<Text>();
        }

        private RoomSelection DraftSelection()
        {
            var map = maps[mapIndex];
            return new RoomSelection(map.Id, map.ContentVersion, draftGoal, 1);
        }

        private Task EnterRoomAsync(bool host)
        {
            string nickname = MultiplayerNickname.Normalize(nicknameInput.text);
            if (string.IsNullOrEmpty(nickname)) throw new InvalidOperationException(NicknameHint());
            MultiplayerNickname.SaveLocal(nickname);
            nicknameInput.SetTextWithoutNotify(nickname);
            return host ? room.HostAsync(DraftSelection()) : room.JoinAsync(codeInput.text.Trim());
        }

        private string NicknameHint() => string.IsNullOrWhiteSpace(nicknameInput.text)
            ? "닉네임을 입력하세요."
            : $"닉네임은 {MultiplayerNickname.MaxLength}자 이내로 입력하세요. 꺾쇠(< >), 줄바꿈, 숨은 문자는 빼 주세요.";

        private void ChangeMap(int step)
        {
            if (!MayConfigure || maps == null || maps.Count < 2) return;
            int current = room?.IsOpen == true ? FindSelection(room.Selection) : mapIndex;
            var next = (Math.Max(0, current) + step + maps.Count) % maps.Count;
            if (room?.IsOpen == true)
            {
                var selected = maps[next];
                var currentSelection = room.Selection;
                var updated = new RoomSelection(selected.Id, selected.ContentVersion, currentSelection.Goal,
                    checked(currentSelection.Revision + 1));
                Run(() => room.SelectAsync(updated), "맵을 변경하는 중…");
                return;
            }
            mapIndex = next;
            Refresh();
        }

        private void ChangeGoal(int delta)
        {
            if (!MayConfigure) return;
            if (room?.IsOpen == true)
            {
                var selected = room.Selection;
                var updated = new RoomSelection(selected.MapId, selected.ContentVersion,
                    Mathf.Clamp(selected.Goal + delta, 100, 1000), checked(selected.Revision + 1));
                Run(() => room.SelectAsync(updated), "목표를 변경하는 중…");
                return;
            }
            draftGoal = Mathf.Clamp(draftGoal + delta, 100, 1000);
            Refresh();
        }

        private bool MayConfigure => !pending && room?.IsBusy != true &&
            (room?.IsOpen != true || (room.IsHost && !room.IsLocked));

        private int FindSelection(RoomSelection selection)
        {
            if (maps != null)
                for (int i = 0; i < maps.Count; i++)
                    if (maps[i].Id == selection.MapId && maps[i].ContentVersion == selection.ContentVersion)
                        return i;
            return -1;
        }

        private async Task StartRoundAsync()
        {
            var connection = room;
            var launch = MultiplayerRoomServices.StartRound;
            if (connection == null || launch == null || !connection.IsHost) return;
            var selection = await connection.LockForStartAsync();
            try
            {
                if (FindSelection(selection) < 0)
                    throw new InvalidOperationException("선택한 맵 버전이 이 빌드에 없습니다.");
                await launch(connection, selection);
            }
            catch
            {
                if (connection.IsOpen && connection.IsLocked)
                    await connection.UnlockAsync();
                throw;
            }
        }

        private async Task CloseAsync()
        {
            if (room?.IsOpen == true) await room.LeaveAsync();
            if (this == null) return;
            var callback = onClose;
            onClose = null;
            gameObject.SetActive(false);
            visible = null;
            Destroy(gameObject);
            if (previousSelection != null && previousSelection.activeInHierarchy)
                EventSystem.current?.SetSelectedGameObject(previousSelection);
            callback?.Invoke();
        }

        private async void Run(Func<Task> operation, string progress)
        {
            if (pending || room?.IsBusy == true) return;
            pending = true;
            notice = progress;
            Refresh();
            try
            {
                await operation();
                notice = null;
            }
            catch (Exception error)
            {
                notice = error.GetBaseException().Message;
            }
            finally
            {
                pending = false;
                if (this != null && isActiveAndEnabled) Refresh();
            }
        }

        private void Refresh()
        {
            if (leave == null) return;
            bool open = room?.IsOpen == true;
            bool idle = !pending && room?.IsBusy != true;
            if (!open && MultiplayerRoomServices.ReturnNotice != null)
            {
                notice = MultiplayerRoomServices.ReturnNotice;
                MultiplayerRoomServices.ReturnNotice = null;
            }
            else if (previouslyOpen && !open && idle) notice = "방 연결이 종료됐습니다.";
            previouslyOpen = open;
            int index = open ? FindSelection(room.Selection) : mapIndex;
            bool compatible = maps != null && index >= 0 && index < maps.Count;
            int goal = open ? room.Selection.Goal : draftGoal;
            heading.text = open ? "게임 대기실" : "멀티 플레이";
            mapName.text = compatible ? maps[index].DisplayName : open ? "지원하지 않는 맵" : "사용 가능한 맵 없음";
            goalText.text = goal.ToString("N0");
            previousMap.interactable = nextMap.interactable = MayConfigure && maps != null && maps.Count > 1;
            lowerGoal.interactable = MayConfigure && goal > 100;
            raiseGoal.interactable = MayConfigure && goal < 1000;
            entry.gameObject.SetActive(!open);
            lobby.gameObject.SetActive(open);
            bool hasNickname = !string.IsNullOrEmpty(MultiplayerNickname.Normalize(nicknameInput.text));
            nicknameInput.interactable = !open && idle && room != null;
            create.interactable = idle && room != null && compatible && hasNickname;
            codeInput.interactable = idle && room != null;
            join.interactable = idle && room != null && hasNickname && !string.IsNullOrWhiteSpace(codeInput.text);
            leave.interactable = idle;
            leaveLabel.text = open ? "방 나가기" : "뒤로";

            string hint = room == null ? "이 빌드에서는 온라인 방 연결을 사용할 수 없습니다." : "";
            if (open)
            {
                codeText.text = "참가 코드   " + room.Code;
                copy.interactable = idle && !string.IsNullOrEmpty(room.Code);
                string rosterSummary = $"참가 인원   {room.PlayerCount} / 4     ·     {(room.IsHost ? "방장" : "참가자")}";
                var roster = room as IRoomRoster;
                int ready = roster?.ReadyPlayerCount ?? room.PlayerCount;
                if (room.IsHost && roster != null)
                    rosterSummary += $"     ·     맵 확인 {ready}/{room.PlayerCount}";
                var labels = roster?.PlayerLabels;
                if (labels != null)
                    for (int i = 0; i < labels.Count; i++)
                        rosterSummary += (i % 2 == 0 ? "\n" : "   ·   ") + labels[i];
                rosterText.text = rosterSummary;
                start.gameObject.SetActive(room.IsHost);
                start.interactable = idle && room.IsHost && !room.IsLocked && compatible &&
                    room.PlayerCount >= 2 && room.PlayerCount <= 4 && ready == room.PlayerCount &&
                    MultiplayerRoomServices.StartRound != null;
                if (!compatible) hint = "이 빌드에 방장이 선택한 맵 또는 같은 버전이 없습니다. 게임 버전을 확인하세요.";
                else if (room.IsLocked) hint = "게임 시작을 준비하고 있습니다.";
                else if (!room.IsHost) hint = "방장이 맵과 목표 금액을 정합니다.";
                else if (MultiplayerRoomServices.StartRound == null) hint = "이 빌드에서는 경기 시작을 사용할 수 없습니다.";
                else if (room.PlayerCount < 2) hint = "2명부터 시작할 수 있습니다.";
                else if (ready != room.PlayerCount) hint = "참가자가 선택한 맵을 확인하고 있습니다.";
            }
            if (!open && room != null && !hasNickname) status.text = NicknameHint();
            else status.text = string.IsNullOrEmpty(notice) ? hint : notice;
        }

        private void OnDestroy()
        {
            if (visible == this) visible = null;
            if (room == null) return;
            room.Changed -= Refresh;
            if (!ReferenceEquals(MultiplayerRoomServices.PendingRoom, room)) room.Dispose();
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private Text Label(Transform parent, string value, float x, float y, float w, float h, int size,
            bool center = false)
        {
            var text = Rect("Label", parent, x, y, w, h).gameObject.AddComponent<Text>();
            text.text = value;
            text.font = font;
            text.fontSize = size;
            text.color = Ink;
            text.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        private InputField MakeInput(Transform parent, string name, string prompt, float x, float y,
            float width, float height, int limit)
        {
            var field = Rect(name, parent, x, y, width, height);
            var background = field.gameObject.AddComponent<Image>();
            background.color = Color.white;
            var input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            input.characterLimit = limit;
            input.textComponent = Label(field, "", 12, 0, width - 24, height, 21);
            var placeholder = Label(field, prompt, 12, 0, width - 24, height, 21);
            placeholder.color = new Color32(110, 107, 98, 255);
            input.placeholder = placeholder;
            input.onValueChanged.AddListener(_ => Refresh());
            return input;
        }

        private Button MakeButton(Transform parent, string value, float x, float y, float w, float h, Action click)
        {
            var face = Rect(value, parent, x, y, w, h);
            var image = face.gameObject.AddComponent<Image>();
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Forest;
            colors.highlightedColor = new Color32(73, 104, 72, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(32, 55, 38, 255);
            colors.disabledColor = Dim;
            button.colors = colors;
            Label(face, value, 3, 0, w - 6, h, 19, true).color = Color.white;
            button.onClick.AddListener(() => click());
            return button;
        }
    }
}
