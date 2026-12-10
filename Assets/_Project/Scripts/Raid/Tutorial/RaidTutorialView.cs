using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class RaidTutorialView
{
    private const int FrameColumns = 6;
    private const int FrameRows = 8;
    private const int FrameCount = FrameColumns * FrameRows;
    private const int AnimationFps = 8;
    private const float CardWidth = 1456f;
    private const float CardHeight = 744f;
    private const float RailWidth = 224f;
    private const float ContentX = RailWidth + 32f;
    private const float ContentWidth = CardWidth - ContentX - 32f;
    private const float RowsY = 144f;
    private const float RowStep = 64f;

    private static readonly Color Paper = GamePanelStyle.Cream;
    private static readonly Color Ink = GamePanelStyle.Ink;
    private static readonly Color Leather = GamePanelStyle.Leather;
    private static readonly Color Walnut = GamePanelStyle.Walnut;
    private static readonly Color Field = new Color32(230, 204, 174, 255);
    private static readonly Color Selected = new Color32(222, 190, 154, 255);
    private static readonly Color Divider = new Color32(207, 178, 150, 255);
    private static readonly Color MutedInk = new Color32(111, 84, 70, 255);
    private static readonly Color RailText = new Color32(234, 211, 187, 255);
    private static readonly Color VideoWell = new Color32(43, 34, 30, 255);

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
    private readonly Func<string, Texture2D> loadClip;
    private readonly GamePanelStyle style;
    private readonly Font bodyFont, titleFont;
    private readonly Text progress, title, tip, nextText, backText, pauseText;
    private readonly (Image Surface, Image Keycap, Text Key, Text Action)[] rows =
        new (Image, Image, Text, Text)[4];
    private readonly (Button Button, Text Label)[] chapters;
    private readonly RawImage motion;
    private readonly RectTransform playbackFill;
    private readonly Button back, next, pause;
    private float elapsed;
    private int index;
    private int lastFrame = -1;
    private int activeRow = -1;
    private bool paused;

    internal static RaidTutorialView Create(Transform host, Action finish, Func<string, Texture2D> loadClip = null)
        => new RaidTutorialView(host, finish, loadClip);

    private RaidTutorialView(Transform host, Action finish, Func<string, Texture2D> loadClip)
    {
        this.finish = finish;
        this.loadClip = loadClip ?? (clip => Resources.Load<Texture2D>("RaidTutorial/" + clip));
        pages = CreatePages();
        style = GamePanelStyle.Current;
        bodyFont = Resources.Load<Font>("Paperlogy-5Medium") ?? style?.Body ??
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleFont = style?.Body ?? bodyFont;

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

        var shade = Rect(root.transform, "Backdrop", 0, 0, 0, 0);
        Stretch(shade);
        Surface(shade, new Color(0.12f, 0.08f, 0.06f, 0.62f), false).raycastTarget = true;

        var card = Rect(root.transform, "Tutorial Card", 0, 0, CardWidth, CardHeight);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;
        Surface(card, Paper);
        if (style != null && style.Surface != null) card.gameObject.AddComponent<Mask>();
        var rail = Rect(card, "Chapter Rail", 0, 0, RailWidth, CardHeight);
        Surface(rail, Walnut, false);
        Label(rail, "Guide title", 24, 24, RailWidth - 48, 48, "첫 약탈 가이드", 26, Paper, titleFont);

        chapters = new (Button, Text)[pages.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            int chapter = i;
            var button = MakeButton(rail, $"Chapter {i + 1}", 12, 104 + i * 56, RailWidth - 24, 48,
                pages[i].Title, Walnut, RailText, 22, () => Show(chapter), out var label, TextAnchor.MiddleLeft,
                onDarkSurface: true);
            chapters[i] = (button, label);
        }
        MakeButton(rail, "Skip", 16, 660, RailWidth - 32, 48, "건너뛰기", Leather, Paper, 20, finish, out _,
            onDarkSurface: true);

        title = Label(card, "Page title", ContentX, 24, 648, 56, "", 44, Ink, titleFont);
        progress = Label(card, "Page counter", ContentX + ContentWidth - 88, 32, 88, 40, "", 20, MutedInk,
            alignment: TextAnchor.MiddleRight);
        Surface(Rect(card, "Header rule", ContentX, 92, ContentWidth, 1), Divider, false);

        for (int i = 0; i < rows.Length; i++)
        {
            var row = Rect(card, "Action row", ContentX, RowsY + i * RowStep, 400, 56);
            var highlight = Surface(row, Color.clear);
            var keycap = Surface(Rect(row, "Keycap", 12, 8, 128, 40), Field);
            var key = Label(keycap.transform, "Key", 4, 0, 120, 40, "", 20, Ink,
                alignment: TextAnchor.MiddleCenter);
            key.resizeTextForBestFit = true;
            key.resizeTextMinSize = 14;
            key.resizeTextMaxSize = 20;
            var action = Label(row, "Action", 156, 0, 236, 56, "", 23, Ink);
            rows[i] = (highlight, keycap, key, action);
        }

        tip = Label(card, "Tip", ContentX + 12, 0, 376, 76, "", 21, MutedInk,
            alignment: TextAnchor.UpperLeft);
        tip.lineSpacing = 1.36f;

        var demo = Rect(card, "Demonstration", ContentX + 424, 120, ContentWidth - 424, 472);
        Surface(demo, Walnut);
        var well = Rect(demo, "Video well", 12, 12, 720, 405);
        Surface(well, VideoWell);
        if (style != null && style.Surface != null) well.gameObject.AddComponent<Mask>();
        var picture = Rect(well, "Loop", 0, 0, 0, 0);
        Stretch(picture);
        motion = picture.gameObject.AddComponent<RawImage>();
        motion.raycastTarget = false;

        var track = Rect(demo, "Playback track", 16, 440, 552, 4);
        Surface(track, Leather, false);
        playbackFill = Rect(track, "Playback progress", 0, 0, 552, 4);
        Surface(playbackFill, Selected, false);
        pause = MakeButton(demo, "Pause", 584, 424, 144, 36, "영상 멈춤", Leather, Paper, 18,
            TogglePause, out pauseText, onDarkSurface: true);

        Surface(Rect(card, "Footer rule", ContentX, 632, ContentWidth, 1), Divider, false);
        back = MakeButton(card, "Previous", ContentX + ContentWidth - 264, 660, 104, 48,
            "이전", Field, Ink, 22, () => Show(index - 1), out backText);
        next = MakeButton(card, "Next", ContentX + ContentWidth - 148, 660, 148, 48,
            "다음", Leather, Paper, 22, Advance, out nextText);

        Show(0);
    }

    private static Page[] CreatePages()
    {
        string Key(KeyboardAction action) => KeyboardBindings.Current.ShortLabel(action);
        string forward = Key(KeyboardAction.MoveForward);
        string movement = string.Join("  ", forward, Key(KeyboardAction.MoveLeft),
            Key(KeyboardAction.MoveBackward), Key(KeyboardAction.MoveRight));
        string jump = Key(KeyboardAction.Jump);
        string interact = Key(KeyboardAction.Interact);
        var slots = new string[PlayerInventory.QuickSlotCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = KeyboardBindings.Current.QuickLabel(i);

        return new[]
        {
            new Page("기본 조작", $"아이템 가까이에서 {interact} 키를\n길게 눌러 주워요.", "Controls",
                (movement, "이동"), (jump, "점프"), (Key(KeyboardAction.Sneak), "조용히 걷기"), (interact, "상호작용")),
            new Page("문 열기", $"현관은 문 앞에서 {interact} 키를\n누르면 들어갈 수 있어요.", "Door",
                ($"{forward} + {jump}", "실내 문에 뛰어 붙기"), (forward, "손잡이 높이까지 오르기"),
                (interact, "손잡이에서 문 열기"), (jump, "문에서 내려오기")),
            new Page("인벤토리", "아이템을 옮기면서 돌리면\n좁은 빈칸에도 넣을 수 있어요.", "Inventory",
                (Key(KeyboardAction.Inventory), "가방 열고 닫기"), ("드래그", "아이템 옮기기"),
                (Key(KeyboardAction.RotateItem), "드래그 중 회전")),
            new Page("퀵슬롯", "가방을 닫은 뒤 등록한\n퀵슬롯 키를 눌러요.", "QuickSlot",
                ("드래그", "가방에서 슬롯에 등록"), (string.Join("  ", slots), "슬롯 선택"),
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
        tip.rectTransform.anchoredPosition = new Vector2(ContentX + 12, -(RowsY + page.Rows.Length * RowStep + 20));
        progress.text = $"{index + 1} / {pages.Length}";
        for (int i = 0; i < chapters.Length; i++)
        {
            bool selected = i == index;
            var chapter = chapters[i];
            chapter.Label.color = selected ? Ink : RailText;
            ButtonColors(chapter.Button, selected ? Selected : Walnut, chapter.Label.color);
        }
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            bool visible = i < page.Rows.Length;
            row.Surface.gameObject.SetActive(visible);
            if (!visible) continue;
            row.Key.text = page.Rows[i].Key;
            row.Action.text = page.Rows[i].Action;
            row.Surface.color = Color.clear;
            row.Keycap.color = Field;
        }

        motion.texture = loadClip(page.Clip);
        motion.enabled = motion.texture != null;
        pause.interactable = motion.enabled;
        paused = false;
        pauseText.text = "영상 멈춤";
        elapsed = 0f;
        lastFrame = -1;
        activeRow = -1;
        playbackFill.localScale = new Vector3(0f, 1f, 1f);
        back.interactable = index > 0;
        backText.color = back.interactable ? Ink : MutedInk;
        nextText.text = index == pages.Length - 1 ? "게임 시작" : "다음";
        Tick(0f);
        if (index == 0 && EventSystem.current?.currentSelectedGameObject == back.gameObject)
            FocusNext();
    }

    private void TogglePause()
    {
        paused = !paused;
        pauseText.text = paused ? "영상 재생" : "영상 멈춤";
    }

    internal void Tick(float deltaTime)
    {
        if (!motion.enabled || paused) return;
        elapsed = (elapsed + deltaTime) % (FrameCount / (float)AnimationFps);
        int frame = (int)(elapsed * AnimationFps);
        if (frame == lastFrame) return;
        lastFrame = frame;

        float x = (frame % FrameColumns) / (float)FrameColumns;
        float y = (FrameRows - 1 - frame / FrameColumns) / (float)FrameRows;
        float u = 0.5f / motion.texture.width;
        float v = 0.5f / motion.texture.height;
        motion.uvRect = new Rect(x + u, y + v, 1f / FrameColumns - 2f * u, 1f / FrameRows - 2f * v);
        playbackFill.localScale = new Vector3((frame + 1f) / FrameCount, 1f, 1f);

        int nextRow = Mathf.Min(frame / (FrameCount / 4), pages[index].Rows.Length - 1);
        if (nextRow == activeRow) return;
        if (activeRow >= 0)
        {
            rows[activeRow].Surface.color = Color.clear;
            rows[activeRow].Keycap.color = Field;
        }
        activeRow = nextRow;
        rows[activeRow].Surface.color = new Color32(238, 214, 184, 255);
        rows[activeRow].Keycap.color = Selected;
    }

    private Button MakeButton(Transform parent, string name, float x, float y, float width, float height,
        string text, Color background, Color foreground, int fontSize, Action press, out Text label,
        TextAnchor alignment = TextAnchor.MiddleCenter, bool onDarkSurface = false)
    {
        var image = Surface(Rect(parent, name, x, y, width, height), Color.white);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ButtonColors(button, background, foreground);
        label = Label(image.transform, "Text", 16, 0, width - 32, height, text, fontSize, foreground,
            alignment: alignment);
        AddFocusOutline(image, onDarkSurface ? Selected : Ink);
        button.onClick.AddListener(() => press());
        return button;
    }

    private static void AddFocusOutline(Image image, Color color)
    {
        var outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(2f, -2f);
        outline.enabled = false;
        var events = image.gameObject.AddComponent<EventTrigger>();
        var select = new EventTrigger.Entry { eventID = EventTriggerType.Select };
        select.callback.AddListener(_ => outline.enabled = true);
        var deselect = new EventTrigger.Entry { eventID = EventTriggerType.Deselect };
        deselect.callback.AddListener(_ => outline.enabled = false);
        events.triggers.Add(select);
        events.triggers.Add(deselect);
    }

    private static void ButtonColors(Button button, Color background, Color foreground)
    {
        var colors = button.colors;
        var feedback = background == Leather ? VideoWell : foreground;
        colors.normalColor = background;
        colors.highlightedColor = Color.Lerp(background, feedback, .08f);
        colors.selectedColor = Color.Lerp(background, feedback, .17f);
        colors.pressedColor = Color.Lerp(background, feedback, .24f);
        colors.disabledColor = Color.Lerp(background, Paper, .62f);
        colors.fadeDuration = .08f;
        button.colors = colors;
    }

    private Image Surface(RectTransform rect, Color color, bool rounded = true)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (rounded && style != null && style.Surface != null)
        {
            style.Paint(image, color);
            image.pixelsPerUnitMultiplier = 3f;
        }
        return image;
    }

    private Text Label(Transform parent, string name, float x, float y, float width, float height,
        string text, int size, Color color, Font font = null, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font ?? bodyFont;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
