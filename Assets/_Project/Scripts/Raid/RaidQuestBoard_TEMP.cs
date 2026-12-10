using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Runtime-only board keeps the integration independent of scene serialization.
internal sealed class RaidQuestBoard_TEMP : MonoBehaviour
{
    private GameManager manager;
    private GameObject board, canvas, panel, hud;
    private Text hudText, hudHeader, notice;
    private readonly Text[] offers = new Text[3];
    private readonly Button[] rerolls = new Button[3];
    private readonly Button[] offerButtons = new Button[3];
    private Button acceptButton;
    private bool locked, chasing;
    private TownInteractable boardPoint;  // 마을 게시판 상호작용 지점(첫날 튜토리얼 중에는 끈다)

    // 퀘스트창(HUD)은 게시판에 한 번 말을 걸기 전까지 보이지 않는다(수락한 퀘스트가 있으면 보인다, 불러온 저장 등).
    private static bool boardVisited;
    private static bool QuestHudUnlocked => boardVisited || RaidQuest_TEMP.HasActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetBoardVisited() => boardVisited = false;
    private bool hudExpanded = true;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private GameObject previousSelection;
    private NpcBrain[] residents = Array.Empty<NpcBrain>();
    private float nextScan;
    private Font font;
    private Material boardMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (FindFirstObjectByType<RaidQuestBoard_TEMP>() != null) return;
        var root = new GameObject("RaidQuestSystem_TEMP");
        DontDestroyOnLoad(root);
        root.AddComponent<RaidQuestBoard_TEMP>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += SceneLoaded;
        BuildCanvas();
        SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        BindManager(null);
        CloseBoard();
        if (boardMaterial != null) Destroy(boardMaterial);
    }

    private void BindManager(GameManager next)
    {
        if (manager == next) return;
        if (manager != null) { manager.OnRaidEnded -= RaidEnded; manager.OnRaidStarted -= RaidStarted; }
        manager = next;
        if (manager != null) { manager.OnRaidEnded += RaidEnded; manager.OnRaidStarted += RaidStarted; }
    }

    private void RaidStarted(string _) => RaidQuest_TEMP.BeginRaid();
    private void RaidEnded(RaidEndReason reason) => RaidQuest_TEMP.FinishRaid(reason, InventoryProvider.Current);
    private static bool ShowsQuestHud(string sceneName) => GameManager.IsRaidScene(sceneName) ||
        sceneName == GameManager.DefaultSettlementSceneName || sceneName == "01_Nest";

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CloseBoard();
        board = null;
        residents = Array.Empty<NpcBrain>();
        chasing = false;
        if (scene.name == GameManager.DefaultSettlementSceneName) CreateBoard();
        if (GameManager.IsRaidScene(scene.name) && RaidQuest_TEMP.HasPending && !RaidQuest_TEMP.InRaid)
            RaidQuest_TEMP.BeginRaid();
        hudExpanded = true;
        UpdateHudLayout();
        hud.SetActive(ShowsQuestHud(scene.name) && !TownTutorialDay1.InProgress && QuestHudUnlocked);
    }

    private void CreateBoard()
    {
        var signpost = GameObject.Find("InteractPoint_Signpost");
        if (signpost == null) { Debug.LogWarning("[RaidQuest] 마을 이정표를 찾지 못해 게시판을 만들 수 없습니다."); return; }
        board = new GameObject("QuestBoard_TEMP");
        board.transform.position = signpost.transform.position + new Vector3(2.2f, 0f, 0f);
        var interact = board.AddComponent<TownInteractable>();
        boardPoint = interact;
        interact.enabled = !TownTutorialDay1.InProgress;
        interact.SetLabel("퀘스트 게시판");
        interact.OnInteracted += _ => OpenBoard();
        var asset = Resources.Load<GameObject>("QuestBoard/QuestBoard");
        var texture = Resources.Load<Texture2D>("QuestBoard/QuestBoardTexture");
        if (asset != null && texture != null)
        {
            var model = Instantiate(asset, board.transform);
            model.name = "QuestBoard_Model";
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader != null)
                {
                    if (boardMaterial == null)
                    {
                        boardMaterial = new Material(shader) { name = "QuestBoard_Texture_TEMP" };
                        boardMaterial.mainTexture = texture;
                    }
                    foreach (var renderer in renderers)
                    {
                        var materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++) materials[i] = boardMaterial;
                        renderer.sharedMaterials = materials;
                    }
                }

                // Fit the imported model to the existing interaction point regardless of FBX units or pivot.
                var bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.y > .001f)
                {
                    model.transform.localScale *= 2f / bounds.size.y;
                    bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    model.transform.position += new Vector3(board.transform.position.x - bounds.center.x,
                        board.transform.position.y - bounds.min.y, board.transform.position.z - bounds.center.z);
                }
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                return;
            }
            Destroy(model);
        }
        Debug.LogWarning("[RaidQuest] 게시판 모델 또는 텍스처를 불러오지 못해 임시 모양을 표시합니다.");
        var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sign.name = "Board"; sign.transform.SetParent(board.transform, false);
        sign.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        sign.transform.localScale = new Vector3(1.3f, 1f, .12f);
        Destroy(sign.GetComponent<Collider>());
        var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = "Post"; post.transform.SetParent(board.transform, false);
        post.transform.localPosition = new Vector3(0f, .45f, 0f);
        post.transform.localScale = new Vector3(.16f, .9f, .16f);
        Destroy(post.GetComponent<Collider>());
    }

    private void Update()
    {
        BindManager(GameManager.Instance);
        if (panel.activeSelf && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseBoard();
        string sceneName = SceneManager.GetActiveScene().name;
        bool isRaid = GameManager.IsRaidScene(sceneName);
        // 첫날 튜토리얼 동안에는 퀘스트 HUD를 숨기고 게시판 상호작용을 막는다(끝나면 되돌린다).
        bool tutorial = TownTutorialDay1.InProgress;
        if (boardPoint != null && boardPoint.enabled == tutorial) boardPoint.enabled = !tutorial;
        bool showHud = ShowsQuestHud(sceneName) && !panel.activeSelf && !tutorial && QuestHudUnlocked;
        if (hud.activeSelf != showHud) hud.SetActive(showHud);
        if (!showHud) return;
        if (!SettingsController.IsOpen && !TitleScreenFade.IsActive &&
            UnityEngine.InputSystem.Keyboard.current?.xKey.wasPressedThisFrame == true)
        {
            hudExpanded = !hudExpanded;
            UpdateHudLayout();
        }
        if (!RaidQuest_TEMP.HasActive)
        {
            hudHeader.text = $"퀘스트  [X] {(hudExpanded ? "접기" : "펼치기")}";
            hudText.text = "수락한 퀘스트가 없습니다.\n마을 게시판에서 의뢰를 수락하세요.";
            return;
        }
        hudHeader.text = $"퀘스트  ({Math.Min(RaidQuest_TEMP.Attempts + 1, 3)}/3일)    [X] {(hudExpanded ? "접기" : "펼치기")}";
        if (isRaid)
        {
            if (!RaidQuest_TEMP.InRaid && RaidQuest_TEMP.HasPending &&
                (GameManager.Instance == null || GameManager.Instance.CurrentPhase == DayPhase.NightRaid))
                RaidQuest_TEMP.BeginRaid();
            if (Time.unscaledTime >= nextScan)
            {
                residents = FindObjectsByType<NpcBrain>(FindObjectsSortMode.None);
                nextScan = Time.unscaledTime + 1f;
            }
            bool nowChasing = false;
            foreach (var resident in residents) if (resident != null && resident.StateName == "Chase") nowChasing = true;
            if (nowChasing) RaidQuest_TEMP.WasChased = true;
            if (chasing && !nowChasing) RaidQuest_TEMP.EscapedChase = true;
            chasing = nowChasing;
            foreach (var box in FindObjectsByType<RaidUtilityHideBox>(FindObjectsSortMode.None))
                if (box.ContainsPlayer) { RaidQuest_TEMP.Hid = true; break; }
        }
        var lines = new System.Collections.Generic.List<string>();
        foreach (var state in RaidQuest_TEMP.Active)
        {
            bool ready = RaidQuest_TEMP.Evaluate(state, isRaid ? InventoryProvider.Current : null, out string progress);
            string status = state.Completed ? "완료" : state.Expired ? "기간 종료" : isRaid && ready ? "탈출하면 완료" : progress;
            lines.Add($"{state.Quest.Name} · {status}");
        }
        if (RaidQuest_TEMP.SpawnFailed) lines.Add("필수 아이템 배치 실패 · 이번 약탈은 횟수에서 제외");
        hudText.text = string.Join("\n", lines);
    }

    private void OpenBoard()
    {
        if (locked || TownInputLock.IsLocked || SettingsController.IsOpen) return;
        boardVisited = true;
        int day = GameManager.Instance != null ? GameManager.Instance.CurrentDay : 1;
        if (!RaidQuest_TEMP.HasPending && RaidQuest_TEMP.BoardDay != day)
        {
            RaidQuest_TEMP.Active.Clear();
            RaidQuest_TEMP.BoardDay = day;
            for (int i = 0; i < 3; i++) { RaidQuest_TEMP.Offers[i] = Pick(i); RaidQuest_TEMP.Rerolled[i] = false; }
        }
        previousCursorLock = Cursor.lockState; previousCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        TownInputLock.Lock(); locked = true; panel.SetActive(true); Refresh();
        if (EventSystem.current != null && !RaidQuest_TEMP.HasActive)
            EventSystem.current.SetSelectedGameObject(acceptButton.gameObject);
    }

    private static int Pick(int slot)
    {
        int start = slot == 2 ? 13 : 0, end = slot == 2 ? 20 : 13;
        var choices = new System.Collections.Generic.List<int>();
        for (int i = start; i < end; i++)
        {
            bool used = false;
            foreach (int shown in RaidQuest_TEMP.Offers) if (shown == i) used = true;
            if (!used) choices.Add(i);
        }
        return choices[UnityEngine.Random.Range(0, choices.Count)];
    }

    private void Refresh()
    {
        bool active = RaidQuest_TEMP.HasActive;
        notice.text = active ? $"퀘스트 3개 진행 중  ·  {RaidQuest_TEMP.Attempts}/3일 사용" :
            "퀘스트 3개를 함께 수락합니다. 각 칸은 한 번 바꿀 수 있습니다.";
        for (int i = 0; i < 3; i++)
        {
            var quest = RaidQuest_TEMP.Definitions[RaidQuest_TEMP.Offers[i]];
            offers[i].text = $"{quest.Name}\n{quest.Description}";
            rerolls[i].interactable = !active && !RaidQuest_TEMP.Rerolled[i];
            offerButtons[i].interactable = false;
            offerButtons[i].image.color = new Color(.35f, .25f, .16f);
        }
        acceptButton.interactable = !active;
    }

    private void Accept()
    {
        if (RaidQuest_TEMP.HasActive) return;
        foreach (int offer in RaidQuest_TEMP.Offers)
            if (offer < 0 || offer >= RaidQuest_TEMP.Definitions.Length) return;
        foreach (int offer in RaidQuest_TEMP.Offers)
            RaidQuest_TEMP.Active.Add(new RaidQuest_TEMP.QuestProgress { Quest = RaidQuest_TEMP.Definitions[offer] });
        RaidQuest_TEMP.Attempts = 0;
        RaidQuest_TEMP.LastResult = null;
        CloseBoard();
    }

    private void Reroll(int slot)
    {
        if (RaidQuest_TEMP.HasActive || RaidQuest_TEMP.Rerolled[slot]) return;
        RaidQuest_TEMP.Offers[slot] = Pick(slot); RaidQuest_TEMP.Rerolled[slot] = true;
        Refresh();
    }

    private void CloseBoard()
    {
        if (panel != null) panel.SetActive(false);
        if (locked)
        {
            locked = false; TownInputLock.Unlock();
            Cursor.lockState = previousCursorLock; Cursor.visible = previousCursorVisible;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            previousSelection = null;
        }
    }

    private void BuildCanvas()
    {
        font = GamePanelStyle.Current != null && GamePanelStyle.Current.Body != null ? GamePanelStyle.Current.Body :
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvas = new GameObject("QuestCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        var cv = canvas.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 80;
        var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        panel = Box("BoardPanel", canvas.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1000, 680), new Color(.13f, .10f, .08f, .97f));
        TextAt("퀘스트 게시판", panel.transform, new Vector2(0, 275), new Vector2(900, 55), 38);
        notice = TextAt("", panel.transform, new Vector2(0, 220), new Vector2(900, 45), 22);
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            var row = ButtonAt("", panel.transform, new Vector2(-70, 125 - i * 150), new Vector2(730, 115), () => { });
            row.transition = Selectable.Transition.None;
            row.interactable = false;
            offerButtons[i] = row;
            offers[i] = row.GetComponentInChildren<Text>();
            offers[i].fontSize = 25;
            rerolls[i] = ButtonAt("바꾸기", panel.transform, new Vector2(370, 125 - i * 150), new Vector2(130, 70), () => Reroll(slot));
        }
        acceptButton = ButtonAt("수락", panel.transform, new Vector2(-110, -275), new Vector2(200, 60), Accept);
        ButtonAt("닫기", panel.transform, new Vector2(110, -275), new Vector2(200, 60), CloseBoard);
        panel.SetActive(false);
        hud = Box("QuestHud", canvas.transform, new Vector2(1, .5f), new Vector2(-24, 0), new Vector2(540, 300), new Color(.10f, .08f, .06f, .92f));
        ((RectTransform)hud.transform).pivot = new Vector2(1f, .5f);
        hud.GetComponent<Image>().raycastTarget = false;
        hudHeader = TextAt("퀘스트  [X] 접기", hud.transform, Vector2.zero, new Vector2(515, 44), 22);
        var headerRect = (RectTransform)hudHeader.transform;
        headerRect.anchorMin = headerRect.anchorMax = new Vector2(.5f, 1f);
        headerRect.pivot = new Vector2(.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -4f);
        hudHeader.alignment = TextAnchor.MiddleLeft;
        hudText = TextAt("", hud.transform, Vector2.zero, new Vector2(515, 235), 20);
        var textRect = (RectTransform)hudText.transform;
        textRect.anchorMin = textRect.anchorMax = new Vector2(.5f, 0f);
        textRect.pivot = new Vector2(.5f, 0f);
        textRect.anchoredPosition = new Vector2(0f, 8f);
        hudText.alignment = TextAnchor.MiddleLeft;
        hud.SetActive(false);
    }

    private void UpdateHudLayout()
    {
        var rect = (RectTransform)hud.transform;
        rect.sizeDelta = new Vector2(540f, hudExpanded ? 300f : 52f);
        hudText.gameObject.SetActive(hudExpanded);
    }

    private static GameObject Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)obj.transform; rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor; rect.anchoredPosition = pos; rect.sizeDelta = size;
        obj.GetComponent<Image>().color = color; return obj;
    }

    private Text TextAt(string value, Transform parent, Vector2 pos, Vector2 size, int fontSize)
    {
        var obj = new GameObject("Text", typeof(RectTransform), typeof(Text));
        var rect = (RectTransform)obj.transform; rect.SetParent(parent, false); rect.anchoredPosition = pos; rect.sizeDelta = size;
        var text = obj.GetComponent<Text>(); text.text = value; text.font = font; text.fontSize = fontSize;
        text.color = new Color(.98f, .94f, .83f); text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        return text;
    }

    private Button ButtonAt(string value, Transform parent, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var obj = Box("Button", parent, new Vector2(.5f, .5f), pos, size, new Color(.35f, .25f, .16f));
        var button = obj.AddComponent<Button>(); button.onClick.AddListener(action);
        TextAt(value, obj.transform, Vector2.zero, size - new Vector2(20, 10), 24); return button;
    }
}
