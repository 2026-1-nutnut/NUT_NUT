using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Readable detection feedback for every house resident (IThreatSource), in the style of stealth games:
//  - "?" over the head that fills up while they are making up their mind, "!" that pops when they know.
//  - When they are off screen, an arrow at the screen edge points to them (same colour, same glyph).
// Builds its own overlay canvas at runtime; residents register themselves (no scene wiring needed).
[DisallowMultipleComponent]
public sealed class ThreatHud : MonoBehaviour
{
    [SerializeField] private Color curiousColor = new Color(1f, 0.82f, 0.3f);
    [SerializeField] private Color alertColor = new Color(1f, 0.3f, 0.22f);
    [SerializeField, Min(8f), Tooltip("Glyph height at 1080p.")]
    private float iconSize = 54f;
    [SerializeField, Min(8f)] private float arrowSize = 46f;
    [SerializeField, Min(0f), Tooltip("Distance of the edge arrows from the screen border at 1080p.")]
    private float edgeMargin = 56f;
    [SerializeField, Min(0f), Tooltip("Extra space kept free at the top edge (raid timer) at 1080p.")]
    private float topInset = 90f;
    [SerializeField, Range(0f, 1f), Tooltip("Icon opacity when a wall is between the camera and the resident.")]
    private float occludedAlpha = 0.55f;
    [SerializeField, Min(0.01f)] private float popDuration = 0.28f;
    [SerializeField, Min(1f)] private float popScale = 1.7f;
    [SerializeField, Tooltip("Residents further than this from the camera get no on-screen icon (arrows still show).")]
    private float maxIconDistance = 30f;
    [SerializeField] private int sortingOrder = 150;

    private sealed class Widget
    {
        public IThreatSource Source;
        public Transform Owner;
        public RectTransform Icon;
        public Text Back;
        public Text Front;
        public RectTransform FillMask;
        public RectTransform Arrow;
        public RectTransform ArrowTip;
        public Image ArrowImage;
        public Text ArrowGlyph;
        public ThreatLevel Shown;
        public float PopAt = float.NegativeInfinity;
    }

    private static ThreatHud instance;
    private readonly List<Widget> widgets = new List<Widget>();
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private RectTransform canvasRect;
    private Font font;
    private Sprite arrowSprite;
    private AudioClip residentAlertClip;
    private AudioSource residentAlertSource;
    private AudioSource foundMusicSource;
    private const float FoundMusicVolume = 0.5f;
    private const float FoundMusicFadeSeconds = 1f;
    private float foundMusicGain = FoundMusicVolume;
    private bool foundMusicUsesMixer;
    private HeartbeatSfx heartbeat;

    public static int ShownCount { get; private set; } // for tests / debug
    public static int ArrowCount { get; private set; }

    public static void Register(IThreatSource source, GameObject owner)
    {
        if (source == null || owner == null || !Application.isPlaying) return;
        if (instance == null)
        {
            instance = FindFirstObjectByType<ThreatHud>();
            if (instance == null)
            {
                var go = new GameObject("ThreatHud");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.scene);
                instance = go.AddComponent<ThreatHud>();
                go.AddComponent<GrabFeedback>();
                go.AddComponent<HidingFeedback>();
            }
        }
        instance.Add(source, owner.transform);
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        residentAlertClip = Resources.Load<AudioClip>("RaidSfx/sfx_maleFind");
        residentAlertSource = gameObject.AddComponent<AudioSource>();
        residentAlertSource.playOnAwake = false;
        residentAlertSource.spatialBlend = 0f;
        residentAlertSource.pitch = 1f;
        SettingsAudioGain.Bind(residentAlertSource, SettingsAudioChannel.Sfx);
        foundMusicSource = gameObject.AddComponent<AudioSource>();
        foundMusicSource.playOnAwake = false;
        foundMusicSource.spatialBlend = 0f;
        foundMusicSource.volume = FoundMusicVolume;
        foundMusicSource.clip = Resources.Load<AudioClip>("NutNutMusic/Music_heFound");
        var mixer = Resources.Load<UnityEngine.Audio.AudioMixer>("Audio/MainMixer");
        var bgm = mixer != null ? mixer.FindMatchingGroups("Master/BGM") : null;
        if (bgm != null && bgm.Length == 1)
        {
            foundMusicSource.outputAudioMixerGroup = bgm[0];
            foundMusicSource.ignoreListenerVolume = true;
            foundMusicUsesMixer = true;
        }
        var heartbeatObject = new GameObject("Heartbeat SFX");
        heartbeatObject.transform.SetParent(transform, false);
        heartbeat = heartbeatObject.AddComponent<HeartbeatSfx>();
        Build();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (arrowSprite != null) Destroy(arrowSprite.texture);
    }

    private void Build()
    {
        if (canvasRect != null) return;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        canvasRect = (RectTransform)transform;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        arrowSprite = MakeArrowSprite();
    }

    private void Add(IThreatSource source, Transform owner)
    {
        Build();
        foreach (var w in widgets) if (w.Source == source) return;
        var widget = new Widget { Source = source, Owner = owner };

        widget.Icon = NewRect("Threat " + owner.name, canvasRect, new Vector2(iconSize, iconSize * 1.25f));
        widget.Back = NewText("Back", widget.Icon, iconSize);
        widget.Back.color = new Color(0f, 0f, 0f, 0.45f);
        widget.FillMask = NewRect("Fill", widget.Icon, widget.Icon.sizeDelta);
        widget.FillMask.anchorMin = widget.FillMask.anchorMax = new Vector2(0.5f, 0f);
        widget.FillMask.pivot = new Vector2(0.5f, 0f);
        widget.FillMask.anchoredPosition = Vector2.zero;
        widget.FillMask.gameObject.AddComponent<RectMask2D>();
        widget.Front = NewText("Front", widget.FillMask, iconSize);
        var frontRect = widget.Front.rectTransform;
        frontRect.anchorMin = frontRect.anchorMax = new Vector2(0.5f, 0f);
        frontRect.pivot = new Vector2(0.5f, 0f);
        frontRect.anchoredPosition = Vector2.zero;
        frontRect.sizeDelta = widget.Icon.sizeDelta;

        widget.Arrow = NewRect("Edge " + owner.name, canvasRect, new Vector2(arrowSize * 1.6f, arrowSize * 1.6f));
        widget.ArrowTip = NewRect("Tip", widget.Arrow, new Vector2(arrowSize, arrowSize));
        widget.ArrowImage = widget.ArrowTip.gameObject.AddComponent<Image>();
        widget.ArrowImage.sprite = arrowSprite;
        widget.ArrowImage.raycastTarget = false;
        widget.ArrowGlyph = NewText("Glyph", widget.Arrow, arrowSize * 0.62f);
        widget.ArrowGlyph.color = Color.white;

        widget.Icon.gameObject.SetActive(false);
        widget.Arrow.gameObject.SetActive(false);
        widgets.Add(widget);
    }

    private RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private Text NewText(string name, RectTransform parent, float size)
    {
        var rect = NewRect(name, parent, parent.sizeDelta);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        var text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = Mathf.RoundToInt(size);
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private void LateUpdate()
    {
        var camera = Camera.main;
        int shown = 0, arrows = 0;
        bool residentAlerted = false;
        for (int i = widgets.Count - 1; i >= 0; i--)
        {
            var w = widgets[i];
            if (w.Owner == null)
            {
                if (w.Icon != null) Destroy(w.Icon.gameObject);
                if (w.Arrow != null) Destroy(w.Arrow.gameObject);
                widgets.RemoveAt(i);
                continue;
            }
            var level = w.Source.ThreatActive ? w.Source.ThreatLevel : ThreatLevel.None;
            if (level == ThreatLevel.Alert && w.Source is NpcBrain) residentAlerted = true;
            if (level == ThreatLevel.Alert && w.Shown != ThreatLevel.Alert)
            {
                w.PopAt = Time.unscaledTime;
                if (w.Source is NpcBrain resident)
                {
                    float volume = 0.25f * GameSettings.AlertVolume;
                    if (residentAlertClip != null && !resident.TryPlayResidentVoice(residentAlertClip, volume))
                        residentAlertSource.PlayOneShot(residentAlertClip, volume);
                    if (foundMusicSource.clip != null)
                    {
                        if (!foundMusicSource.isPlaying) foundMusicGain = FoundMusicVolume;
                        foundMusicSource.Play();
                    }
                }
            }
            w.Shown = level;
            if (level == ThreatLevel.None || camera == null)
            {
                w.Icon.gameObject.SetActive(false);
                w.Arrow.gameObject.SetActive(false);
                continue;
            }
            if (Place(w, camera, level)) shown++; else arrows++;
        }
        ShownCount = shown;
        ArrowCount = arrows;
        heartbeat.SetThreatened(residentAlerted);
        foundMusicGain = Mathf.MoveTowards(foundMusicGain, residentAlerted ? FoundMusicVolume : 0f,
            FoundMusicVolume * Time.unscaledDeltaTime / FoundMusicFadeSeconds);
        foundMusicSource.volume = foundMusicGain * (foundMusicUsesMixer ? 1f : GameSettings.BgmVolume);
        if (!residentAlerted && foundMusicGain <= 0f && foundMusicSource.isPlaying)
            foundMusicSource.Stop();
    }

    // Returns true when the head icon is used, false when the edge arrow is.
    private bool Place(Widget w, Camera camera, ThreatLevel level)
    {
        bool alert = level == ThreatLevel.Alert;
        var color = alert ? alertColor : curiousColor;
        string glyph = alert ? "!" : "?";
        Vector3 anchor = w.Source.ThreatAnchor;
        Vector3 screen = camera.WorldToScreenPoint(anchor);
        float scale = canvasRect.lossyScale.x > 0f ? canvasRect.lossyScale.x : 1f;
        float margin = edgeMargin * scale;
        var safe = Screen.safeArea;
        bool onScreen = screen.z > 0f && screen.x > safe.xMin + margin * 0.5f && screen.x < safe.xMax - margin * 0.5f &&
                        screen.y > safe.yMin + margin * 0.5f && screen.y < safe.yMax - margin * 0.5f;
        float pop = Mathf.Clamp01((Time.unscaledTime - w.PopAt) / popDuration);
        float popSize = Mathf.Lerp(popScale, 1f, 1f - (1f - pop) * (1f - pop));

        if (onScreen && screen.z <= maxIconDistance)
        {
            w.Arrow.gameObject.SetActive(false);
            w.Icon.gameObject.SetActive(true);
            w.Icon.position = new Vector3(screen.x, screen.y, 0f);
            float bob = Mathf.Sin(Time.unscaledTime * 6f) * 3f * scale;
            w.Icon.position += Vector3.up * bob;
            w.Icon.localScale = Vector3.one * popSize;
            w.Back.text = w.Front.text = glyph;
            bool occluded = Occluded(camera.transform.position, anchor, w.Owner);
            float alpha = occluded ? occludedAlpha : 1f;
            w.Front.color = new Color(color.r, color.g, color.b, alpha);
            w.Back.color = new Color(1f, 1f, 1f, alpha * (alert ? 0f : 0.35f));
            float fill = alert ? 1f : Mathf.Lerp(0.18f, 1f, Mathf.Clamp01(w.Source.ThreatFill));
            w.FillMask.sizeDelta = new Vector2(w.Icon.sizeDelta.x, w.Icon.sizeDelta.y * fill);
            return true;
        }

        w.Icon.gameObject.SetActive(false);
        w.Arrow.gameObject.SetActive(true);
        // Arrows live inside the safe area minus the margins (more at the top, where the raid timer sits).
        var area = Rect.MinMaxRect(safe.xMin + margin, safe.yMin + margin, safe.xMax - margin,
            safe.yMax - margin - topInset * scale);
        var center = area.center;
        var direction = new Vector2(screen.x, screen.y) - center;
        if (screen.z < 0f)
        {
            // Behind the camera: mirror sideways and always point down ("behind you").
            direction = new Vector2(-direction.x, -Mathf.Abs(direction.y) - area.height * 0.25f);
        }
        if (direction.sqrMagnitude < 0.01f) direction = Vector2.down;
        float halfW = area.width * 0.5f, halfH = area.height * 0.5f;
        float t = Mathf.Min(halfW / Mathf.Max(0.001f, Mathf.Abs(direction.x)), halfH / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
        var edge = center + direction * t;
        w.Arrow.position = new Vector3(edge.x, edge.y, 0f);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        w.ArrowTip.localRotation = Quaternion.Euler(0f, 0f, angle);
        w.ArrowTip.anchoredPosition = Quaternion.Euler(0f, 0f, angle) * Vector3.up * (arrowSize * 0.35f);
        float pulse = alert ? 1f + Mathf.Sin(Time.unscaledTime * 12f) * 0.08f : 1f;
        w.Arrow.localScale = Vector3.one * popSize * pulse;
        w.ArrowImage.color = color;
        w.ArrowGlyph.text = glyph;
        w.ArrowGlyph.color = color;
        return false;
    }

    private bool Occluded(Vector3 from, Vector3 to, Transform owner)
    {
        var delta = to - from;
        float length = delta.magnitude;
        if (length < 0.01f) return false;
        int count = Physics.RaycastNonAlloc(from, delta / length, hits, length - 0.1f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var t = hits[i].transform;
            if (t.IsChildOf(owner) || t.GetComponentInParent<PlayerController>() != null) continue;
            return true;
        }
        return false;
    }

    // A soft white triangle pointing up; tinted per resident.
    private static Sprite MakeArrowSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ThreatArrow" };
        var pixels = new Color32[size * size];
        var a = new Vector2(size * 0.5f, size - 4f);
        var b = new Vector2(6f, 8f);
        var c = new Vector2(size - 6f, 8f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            float d = Mathf.Min(EdgeDistance(p, a, b), EdgeDistance(p, b, c), EdgeDistance(p, c, a));
            byte alpha = (byte)(Mathf.Clamp01(d / 1.5f + 0.5f) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // Signed distance to edge a->b, positive inside a counter-clockwise triangle.
    private static float EdgeDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var edge = b - a;
        var normal = new Vector2(-edge.y, edge.x).normalized;
        return Vector2.Dot(p - a, normal);
    }
}
