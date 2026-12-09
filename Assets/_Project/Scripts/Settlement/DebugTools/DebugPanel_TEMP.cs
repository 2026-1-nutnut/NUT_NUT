using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP: 마을과 아이템 연습방에서 F1로 여는 디버그 패널.
// 단계 넘기기: MorningNest → StartRaid("debug") 후 바로 EndRaid(Extracted)로 약탈 후 마을(EveningSort, 다리 위치),
// 그 밖은 GameManager.Instance.AdvancePhase()(EveningSort에서는 취침 연출 없이 바로 다음 날).
// 인벤토리는 InventoryProvider.Current(IInventory)로만 접근한다(PlayerInventory/GridInventory 직접 참조 금지).
// 기본 UI는 DebugCanvas_TEMP(에디터 메뉴 NutNut > Town > Setup Debug Panel (TEMP))에 있다.
// 릴리스 빌드에서는 Awake에서 스스로 꺼진다. 테스트가 끝나면 DebugCanvas_TEMP와 함께 지운다.
public class DebugPanel_TEMP : MonoBehaviour
{
    private static int openCount;
    private static int escapeClosedFrame = -1;

    [Header("루트")]
    [SerializeField] private GameObject panelRoot;

    [Header("도토리")]
    [SerializeField] private Text acornText;
    [SerializeField] private Button add10Button;
    [SerializeField] private Button add100Button;
    [SerializeField] private Button add1000Button;
    [SerializeField] private Button zeroButton;

    [Header("하루 흐름 (GameManager.Instance)")]
    [SerializeField] private Text dayPhaseText;
    [SerializeField] private Button advancePhaseButton;

    [Header("아이템 (에디터 메뉴가 Data/Items, Data/Shop의 ItemData로 채운다)")]
    [SerializeField] private ItemData[] items;
    [SerializeField] private RectTransform listContent;
    [SerializeField, Min(20f)] private float rowHeight = 56f;

    [Header("기타")]
    [SerializeField] private Text statusText;
    [SerializeField] private Button closeButton;
    [SerializeField] private Font font;

    [Header("문구")]
    [SerializeField] private string noInventoryMessage = "인벤토리 없음 (InventoryProvider.Current = null)";
    [SerializeField] private string bagFullMessage = "가방 공간 없음";
    [SerializeField] private string pouchFullMessage = "볼주머니가 이미 차 있음";

    private bool isOpen;
    private bool holdsLock;
    private bool rowsBuilt;
    private int shownAcorns = int.MinValue;
    private GameManager subscribedManager;
    private Text lightingButtonLabel;

    // 디버그 패널이 열려 있거나 이번 프레임에 Esc로 닫혔으면 true. 다른 패널은 이때 Esc를 무시한다.
    public static bool BlocksEscape => openCount > 0 || escapeClosedFrame == Time.frameCount;

    public bool IsOpen => isOpen;

    public void Open()
    {
        if (isOpen)
        {
            return;
        }

        isOpen = true;
        openCount++;
        if (!holdsLock)
        {
            holdsLock = true;
            TownInputLock.Lock();
        }

        BuildRows();
        RefreshLightingLabel();
        SetStatus(InventoryProvider.Current == null ? noInventoryMessage : string.Empty);
        shownAcorns = int.MinValue;
        RefreshAcorns();
        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }
    }

    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        openCount = Mathf.Max(0, openCount - 1);
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        if (holdsLock)
        {
            holdsLock = false;
            TownInputLock.Unlock();
        }
    }

    private void Awake()
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }

        // 릴리스 빌드 보호: 개발 빌드/에디터가 아니면 패널을 쓰지 않는다.
        if (!Debug.isDebugBuild)
        {
            enabled = false;
            return;
        }

        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        Bind(add10Button, () => AddAcorns(10));
        Bind(add100Button, () => AddAcorns(100));
        Bind(add1000Button, () => AddAcorns(1000));
        Bind(zeroButton, ZeroAcorns);
        Bind(advancePhaseButton, AdvancePhase);
        Bind(closeButton, Close);
#if UNITY_EDITOR
        AddItemRoomButton();
#endif
    }

#if UNITY_EDITOR
    private void AddItemRoomButton()
    {
        if (closeButton == null) return;

        bool returning = gameObject.scene.path == GameManager.DebugItemRoomScenePath;
        const float width = 248f;
        const float gap = 16f;
        var closeRect = (RectTransform)closeButton.transform;
        var position = closeRect.anchoredPosition - Vector2.right * ((closeRect.rect.width + width) * .5f + gap);
        var label = AddActionButton("GoToItemRoomButton", position, width, Travel);
        label.text = returning ? "마을로 돌아가기" : "아이템 방으로 가기";
        if (returning && advancePhaseButton != null)
            advancePhaseButton.gameObject.SetActive(false);
    }

    private void Travel()
    {
        if (!isOpen) return;
        var manager = GameManager.Instance;
        bool returning = gameObject.scene.path == GameManager.DebugItemRoomScenePath;
        if (manager != null && (returning ? manager.TryReturnFromDebugItemRoom() : manager.TryEnterDebugItemRoom()))
        {
            if (returning) DebugLightingPreview_TEMP.RememberItemRoomChoice(gameObject.scene);
            Close();
        }
        else
            SetStatus(returning ? "지금은 마을로 돌아갈 수 없어요." : "지금은 아이템 방으로 이동할 수 없어요.");
    }
#endif

    private void AddLightingButton()
    {
        if (!DebugLightingPreview_TEMP.IsSupported(gameObject.scene) || closeButton == null ||
            advancePhaseButton == null || dayPhaseText == null) return;

        // 왼쪽에는 날짜와 단계, 오른쪽에는 조명 전환과 마을 전용 단계 넘기기를 둔다.
        var phaseRect = dayPhaseText.rectTransform;
        var advanceRect = (RectTransform)advancePhaseButton.transform;
        float y = advanceRect.anchoredPosition.y;
        phaseRect.anchoredPosition = new Vector2(-246f, y);
        phaseRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 368f);
        advanceRect.anchoredPosition = new Vector2(316f, y);
        advanceRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 208f);
        float x = advancePhaseButton.gameObject.activeSelf ? 82f : 316f;
        lightingButtonLabel = AddActionButton("ToggleLightingButton", new Vector2(x, y), 208f, ToggleLighting);
        RefreshLightingLabel();
    }

    private Text AddActionButton(string objectName, Vector2 position, float width, UnityEngine.Events.UnityAction action)
    {
        var button = Instantiate(closeButton, closeButton.transform.parent);
        button.name = objectName;
        var rect = (RectTransform)button.transform;
        rect.anchoredPosition = position;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        button.onClick = new Button.ButtonClickedEvent();
        Bind(button, action);
        return button.GetComponentInChildren<Text>(true);
    }

    private void ToggleLighting()
    {
        if (!isOpen) return;
        var scene = gameObject.scene;
        if (!DebugLightingPreview_TEMP.SetNight(scene, !DebugLightingPreview_TEMP.IsNight(scene)))
            SetStatus("이 씬의 조명을 전환할 수 없어요.");
        RefreshLightingLabel();
    }

    private void RefreshLightingLabel()
    {
        if (lightingButtonLabel != null)
            lightingButtonLabel.text = DebugLightingPreview_TEMP.IsNight(gameObject.scene) ? "낮으로 바꾸기" : "밤으로 바꾸기";
    }

    private void OnEnable()
    {
        SubscribeGameManager();
    }

    private void Start()
    {
        // OnEnable 시점에 GameManager가 아직 없었을 수 있어 한 번 더 시도한다.
        SubscribeGameManager();
        RefreshDayPhase();
        AddLightingButton();
    }

    private void OnDisable()
    {
        Close();
        if (subscribedManager != null)
        {
            subscribedManager.OnPhaseChanged -= HandlePhaseChanged;
            subscribedManager.OnDayChanged -= HandleDayChanged;
            subscribedManager = null;
        }
    }

    private void SubscribeGameManager()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager == subscribedManager)
        {
            return;
        }

        if (subscribedManager != null)
        {
            subscribedManager.OnPhaseChanged -= HandlePhaseChanged;
            subscribedManager.OnDayChanged -= HandleDayChanged;
        }

        subscribedManager = manager;
        subscribedManager.OnPhaseChanged += HandlePhaseChanged;
        subscribedManager.OnDayChanged += HandleDayChanged;
    }

    private void HandlePhaseChanged(DayPhase _) => RefreshDayPhase();

    private void HandleDayChanged(int _) => RefreshDayPhase();

    private void AdvancePhase()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            SetStatus("GameManager 없음 (GameManager.Instance = null)");
            return;
        }

        DayPhase before = manager.CurrentPhase;
        if (before == DayPhase.MorningNest)
        {
            // 약탈 씬에는 이 패널이 없으므로 약탈을 바로 끝내 '약탈 후 마을(EveningSort)'로 돌아온다.
            // SceneLoader가 02_HouseRaid를 로드하는 중에 03_Settlement 요청을 받아 이어서 로드한다.
            if (manager.StartRaid(GameManager.DebugRaidZoneId))
            {
                manager.EndRaid(RaidEndReason.Extracted);
            }
        }
        else
        {
            manager.AdvancePhase();
        }

        SetStatus($"단계 넘기기: {before} → {manager.CurrentPhase}");
        RefreshDayPhase();
    }

    private void RefreshDayPhase()
    {
        if (dayPhaseText == null)
        {
            return;
        }

        GameManager manager = GameManager.Instance;
        dayPhaseText.text = manager != null ? $"Day {manager.CurrentDay} / {manager.CurrentPhase}" : "Day - / -";
    }

    private void Update()
    {
        if (NutNut.Multiplayer.MultiplayerRoomServices.ActiveRound.HasValue) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f1Key.wasPressedThisFrame && !SettingsController.IsCapturingKey)
            {
                if (isOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }
            else if (isOpen && keyboard.escapeKey.wasPressedThisFrame)
            {
                // 같은 프레임에 다른 패널이 Esc로 닫히지 않게 표시해 둔다.
                escapeClosedFrame = Time.frameCount;
                Close();
            }
        }

        if (isOpen)
        {
            RefreshAcorns();
        }
    }

    private void AddAcorns(int amount)
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            SetStatus(noInventoryMessage);
            return;
        }

        inventory.AddAcorns(amount);
        SetStatus($"도토리 +{amount} → {inventory.Acorns}");
        RefreshAcorns();
    }

    private void ZeroAcorns()
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            SetStatus(noInventoryMessage);
            return;
        }

        if (inventory.Acorns > 0)
        {
            inventory.SpendAcorns(inventory.Acorns);
        }

        SetStatus($"도토리 0으로 → {inventory.Acorns}");
        RefreshAcorns();
    }

    private void AddItem(ItemData item)
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            SetStatus(noInventoryMessage);
            return;
        }

        if (item == null)
        {
            return;
        }

        SetStatus(inventory.TryAdd(item) ? $"가방 +1 {ItemName(item)}" : bagFullMessage);
    }

    private void SetPouch(ItemData item)
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            SetStatus(noInventoryMessage);
            return;
        }

        if (item == null)
        {
            return;
        }

        if (inventory.GetPouch() != null)
        {
            SetStatus(pouchFullMessage);
            return;
        }

        SetStatus(inventory.TrySetPouch(item) ? $"볼주머니 ← {ItemName(item)}" : pouchFullMessage);
    }

    private void RefreshAcorns()
    {
        if (acornText == null)
        {
            return;
        }

        IInventory inventory = InventoryProvider.Current;
        int acorns = inventory != null ? inventory.Acorns : -1;
        if (acorns == shownAcorns)
        {
            return;
        }

        shownAcorns = acorns;
        acornText.text = inventory != null ? $"도토리 {acorns}" : "도토리 -";
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message ?? string.Empty;
        }
    }

    private void BuildRows()
    {
        if (rowsBuilt || listContent == null)
        {
            return;
        }

        rowsBuilt = true;
        int count = items != null ? items.Length : 0;
        int row = 0;
        for (int i = 0; i < count; i++)
        {
            ItemData item = items[i];
            if (item == null)
            {
                continue;
            }

            CreateRow(item, row);
            row++;
        }

        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, row * rowHeight);
    }

    private void CreateRow(ItemData item, int index)
    {
        var rowObject = new GameObject($"Row_{index}", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)rowObject.transform;
        rect.SetParent(listContent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(6f, -(index + 1) * rowHeight + 3f);
        rect.offsetMax = new Vector2(-6f, -index * rowHeight - 3f);
        rowObject.GetComponent<Image>().color = index % 2 == 0
            ? new Color(0.2f, 0.2f, 0.22f, 0.95f)
            : new Color(0.16f, 0.16f, 0.18f, 0.95f);

        CreateText(rect, ItemName(item), 12f, 330f, TextAnchor.MiddleLeft);
        CreateText(rect, item.category.ToString(), 350f, 120f, TextAnchor.MiddleLeft);
        CreateText(rect, $"원가 {item.baseValue}", 475f, 130f, TextAnchor.MiddleLeft);
        CreateButton(rect, "+1", 615f, 70f, () => AddItem(item));
        CreateButton(rect, "주머니", 695f, 100f, () => SetPouch(item));
    }

    private Text CreateText(RectTransform parent, string value, float x, float width, TextAnchor anchor)
    {
        var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(x, 0f);
        textRect.sizeDelta = new Vector2(width, 0f);
        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = 24;
        text.alignment = anchor;
        text.color = Color.white;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.text = value;
        return text;
    }

    private void CreateButton(RectTransform parent, string label, float x, float width, UnityEngine.Events.UnityAction action)
    {
        var buttonObject = new GameObject($"Button_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
        var buttonRect = (RectTransform)buttonObject.transform;
        buttonRect.SetParent(parent, false);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0f, 0.5f);
        buttonRect.pivot = new Vector2(0f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(x, 0f);
        buttonRect.sizeDelta = new Vector2(width, rowHeight - 14f);
        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.35f, 0.45f, 0.3f);
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        Text text = CreateText(buttonRect, label, 0f, width, TextAnchor.MiddleCenter);
        var textRect = (RectTransform)text.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
    }

    private static string ItemName(ItemData item)
    {
        return string.IsNullOrEmpty(item.displayName) ? item.name : item.displayName;
    }

    private static void Bind(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }

    // 도메인 리로드를 끈 설정에서도 Play마다 깨끗하게 시작한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        openCount = 0;
        escapeClosedFrame = -1;
    }
}
