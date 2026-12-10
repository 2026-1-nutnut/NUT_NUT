using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class RaidTutorialView
{
    private const int FrameColumns = 6;
    private const int FrameRows = 8;
    private const int AnimationFps = 8;
    private static readonly Color Paper = new Color32(247, 232, 203, 255);
    private static readonly Color Ink = new Color32(56, 37, 32, 255);
    private static readonly Color Muted = new Color32(114, 81, 65, 255);
    private static readonly Color Accent = new Color32(100, 50, 37, 255);
    private static readonly Color Line = new Color32(215, 183, 145, 255);
    private static readonly Color Night = new Color32(35, 36, 40, 255);

    private sealed class Page
    {
        internal readonly string Title;
        internal readonly string Tip;
        internal readonly string Clip;
        internal readonly (string Key, string Action)[] Rows;

        internal Page(string title, string tip, string clip, params (string, string)[] rows)
        {
            Title = title;
            Tip = tip;
            Clip = clip;
            Rows = rows;
        }
    }

    private readonly Page[] pages;
    private readonly Action finish;
    private readonly Text progress, title, tip, demoKey, nextText;
    private readonly Text[] keys = new Text[4];
    private readonly Text[] actions = new Text[4];
    private readonly Image[] progressBars;
    private readonly RawImage motion;
    private readonly Button back, next, pause;
    private readonly Text pauseText;
    private float elapsed;
    private int index;
    private int lastFrame = -1;
    private bool paused;

    internal static RaidTutorialView Create(Transform host, Action finish) => new RaidTutorialView(host, finish);

    private RaidTutorialView(Transform host, Action finish)
    {
        this.finish = finish;
        pages = CreatePages();
        var font = Resources.Load<Font>("Paperlogy-5Medium") ??
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("Tutorial Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(host, false);
        if (EventSystem.current == null)
        {
            var events = new GameObject("Tutorial Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(root.transform, false);
        }
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        ImageBlock(root.transform, "Backdrop", 0f, 0f, 1f, 1f, new Color32(18, 13, 15, 219), true);
        var card = ImageBlock(root.transform, "Tutorial Card", .06f, .10f, .94f, .90f, Paper).transform;
        ImageBlock(card, "Rule", .04f, .872f, .96f, .875f, Line);
        Label(card, font, "Guide title", .04f, .888f, .63f, .966f, "첫 약탈 가이드", 29, Accent, true);
        progress = Label(card, font, "Page counter", .817f, .888f, .96f, .961f, "", 20, Muted,
            alignment: TextAnchor.MiddleRight);
        progressBars = new Image[pages.Length];
        for (int i = 0; i < progressBars.Length; i++)
        {
            float left = .73f + i * .0215f;
            progressBars[i] = ImageBlock(card, "Progress", left, .918f, left + .015f, .925f, Line);
        }

        title = Label(card, font, "Page title", .04f, .704f, .40f, .842f, "", 53, Ink, true);
        for (int i = 0; i < keys.Length; i++)
        {
            float top = .691f - .091f * i;
            keys[i] = Label(card, font, "Key", .04f, top - .071f, .199f, top, "", 23, Accent, true);
            actions[i] = Label(card, font, "Action", .208f, top - .075f, .40f, top, "", 23, Ink);
            ImageBlock(card, "Row rule", .04f, top - .078f, .40f, top - .076f, Line);
        }
        tip = Label(card, font, "Tip", .04f, .179f, .40f, .296f, "", 22, Muted);

        var demo = ImageBlock(card, "Demonstration", .43f, .208f, .96f, .832f, Night).transform;
        var frame = Rect(demo, "Frame", .012f, .14f, .988f, .98f);
        var picture = Rect(frame, "Loop", 0f, 0f, 1f, 1f);
        var aspect = picture.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = 16f / 9f;
        motion = picture.gameObject.AddComponent<RawImage>();
        motion.raycastTarget = false;
        ImageBlock(demo, "Demonstration key background", .027f, .03f, .693f, .12f, new Color32(56, 54, 54, 255));
        demoKey = Label(demo, font, "Demonstration key", .045f, .03f, .67f, .12f, "", 19, Paper, true);
        pause = MakeButton(demo, font, "Pause", .728f, .026f, .974f, .124f, "일시정지", Paper, Ink, 17,
            TogglePause, out pauseText);

        ImageBlock(card, "Footer rule", .04f, .148f, .96f, .151f, Line);
        MakeButton(card, font, "Skip", .04f, .032f, .170f, .122f, "건너뛰기", Paper, Accent, 21, finish, out _);
        back = MakeButton(card, font, "Previous", .716f, .032f, .824f, .122f, "이전", new Color32(231, 205, 171, 255),
            Ink, 22, () => Show(index - 1), out _);
        next = MakeButton(card, font, "Next", .842f, .032f, .96f, .122f, "다음", Accent, Color.white, 23,
            Advance, out nextText);

        Show(0);
    }

    private static Page[] CreatePages()
    {
        string Key(KeyboardAction action) => KeyboardBindings.Current.ShortLabel(action);
        string forward = Key(KeyboardAction.MoveForward);
        string movement = string.Join(" / ", forward, Key(KeyboardAction.MoveLeft),
            Key(KeyboardAction.MoveBackward), Key(KeyboardAction.MoveRight));
        string jump = Key(KeyboardAction.Jump);
        string interact = Key(KeyboardAction.Interact);
        string inventory = Key(KeyboardAction.Inventory);
        string rotate = Key(KeyboardAction.RotateItem);
        var slots = new string[PlayerInventory.QuickSlotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = KeyboardBindings.Current.QuickLabel(i);

        return new[]
        {
            new Page("기본 조작", "아이템은 가까이 가서 상호작용 키를 꾹 눌러 주워요.", "Controls",
                (movement, "이동"), (jump, "점프"), (Key(KeyboardAction.Sneak), "조용히 걷기"), (interact, "상호작용")),
            new Page("문 열기", $"현관은 문 앞에서 {interact} 키로 들어가요. 실내 문은 손잡이까지 올라가야 해요.", "Door",
                ($"{forward} + {jump}", "실내 문에 점프해 붙기"), (forward, "손잡이 높이까지 오르기"),
                (interact, "손잡이 앞에서 한 번 누르기"), (jump, "문에서 내려오기")),
            new Page("인벤토리", "아이템의 모양이 빈칸에 들어가도록 방향을 바꿔 보세요.", "Inventory",
                (inventory, "가방 열기 / 닫기"), ("드래그", "아이템 옮기기"), (rotate, "드래그 중 회전")),
            new Page("퀵슬롯", "가방을 닫고 등록한 슬롯을 선택하세요. 도토리는 조준한 뒤에 발사해요.", "QuickSlot",
                ("드래그", "가방에서 슬롯에 등록"), (string.Join(" / ", slots), "슬롯 선택"),
                ("우클릭 유지", "도토리 조준"), ("좌클릭", "도토리 발사"))
        };
    }

    internal void FocusNext()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(next.gameObject);
    }

    private void Advance()
    {
        if (index == pages.Length - 1) finish();
        else Show(index + 1);
    }

    private void Show(int pageIndex)
    {
        if (pageIndex < 0 || pageIndex >= pages.Length) return;
        index = pageIndex;
        var page = pages[index];
        title.text = page.Title;
        tip.text = page.Tip;
        progress.text = $"{index + 1} / {pages.Length}";
        for (int i = 0; i < progressBars.Length; i++) progressBars[i].color = i == index ? Accent : Line;
        for (int i = 0; i < keys.Length; i++)
        {
            bool hasRow = i < page.Rows.Length;
            keys[i].text = hasRow ? page.Rows[i].Key : "";
            actions[i].text = hasRow ? page.Rows[i].Action : "";
        }

        motion.texture = Resources.Load<Texture2D>("RaidTutorial/" + page.Clip);
        motion.enabled = motion.texture != null;
        demoKey.text = "";
        pause.interactable = motion.enabled;
        paused = false;
        pauseText.text = "일시정지";
        elapsed = 0f;
        lastFrame = -1;
        back.interactable = index > 0;
        nextText.text = index == pages.Length - 1 ? "게임 시작" : "다음";
        Tick(0f);
        if (index == 0 && EventSystem.current?.currentSelectedGameObject == back.gameObject)
            FocusNext();
    }

    private void TogglePause()
    {
        paused = !paused;
        pauseText.text = paused ? "재생" : "일시정지";
    }

    internal void Tick(float deltaTime)
    {
        if (!motion.enabled || paused) return;
        const int frameCount = FrameColumns * FrameRows;
        elapsed = (elapsed + deltaTime) % (frameCount / (float)AnimationFps);
        int frame = (int)(elapsed * AnimationFps);
        if (frame == lastFrame) return;
        lastFrame = frame;

        float x = (frame % FrameColumns) / (float)FrameColumns;
        float y = (FrameRows - 1 - frame / FrameColumns) / (float)FrameRows;
        float u = 0.5f / motion.texture.width;
        float v = 0.5f / motion.texture.height;
        motion.uvRect = new Rect(x + u, y + v, 1f / FrameColumns - 2f * u, 1f / FrameRows - 2f * v);
        int step = frame / (frameCount / 4);
        var rows = pages[index].Rows;
        var row = rows[Mathf.Min(step, rows.Length - 1)];
        demoKey.text = $"{row.Key}   {row.Action}";
    }

    private static Button MakeButton(Transform parent, Font font, string name, float xMin, float yMin, float xMax,
        float yMax, string text, Color background, Color foreground, int fontSize, Action press, out Text label)
    {
        var image = ImageBlock(parent, name, xMin, yMin, xMax, yMax, background, true);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = colors.selectedColor = new Color32(255, 225, 188, 255);
        colors.pressedColor = new Color32(218, 185, 156, 255);
        colors.disabledColor = new Color32(204, 193, 177, 160);
        button.colors = colors;
        label = Label(image.transform, font, "Text", 0, 0, 1, 1, text, fontSize, foreground, true, TextAnchor.MiddleCenter);
        button.onClick.AddListener(() => press());
        return button;
    }

    private static Image ImageBlock(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
        Color color, bool raycast = false)
    {
        var image = Rect(parent, name, xMin, yMin, xMax, yMax).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static Text Label(Transform parent, Font font, string name, float xMin, float yMin, float xMax,
        float yMax, string text, int size, Color color, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Rect(parent, name, xMin, yMin, xMax, yMax).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static RectTransform Rect(Transform parent, string name, float xMin, float yMin, float xMax, float yMax)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(xMin, yMin);
        rect.anchorMax = new Vector2(xMax, yMax);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}
