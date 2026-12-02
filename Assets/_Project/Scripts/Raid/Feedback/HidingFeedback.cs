using UnityEngine;
using UnityEngine.UI;

// Tells the player they are hidden or detected. Lives on the ThreatHud object and uses its canvas.
[DisallowMultipleComponent, RequireComponent(typeof(ThreatHud))]
public sealed class HidingFeedback : MonoBehaviour
{
    [SerializeField] private Color hiddenTint = new Color(0.02f, 0.03f, 0.08f, 0.55f);
    [SerializeField] private Color spottedTint = new Color(0.5f, 0.05f, 0.02f, 0.35f);
    [SerializeField, Min(0.01f)] private float fadeSpeed = 4f;

    private Image shade;
    private Text label;
    private PlayerController player;
    private PlayerInteractor interactor;
    private CharacterController body;
    private float amount;

    public bool PlayerHidden { get; private set; }
    public bool HiddenButSpotted { get; private set; }

    private void Awake()
    {
        var rect = (RectTransform)new GameObject("HideShade", typeof(RectTransform)).transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.SetAsFirstSibling();
        shade = rect.gameObject.AddComponent<Image>();
        shade.sprite = MakeVignette();
        shade.raycastTarget = false;
        shade.color = Color.clear;

        var labelRect = (RectTransform)new GameObject("HideLabel", typeof(RectTransform)).transform;
        labelRect.SetParent(transform, false);
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 190f);
        labelRect.sizeDelta = new Vector2(400f, 40f);
        label = labelRect.gameObject.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 26;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        var outline = labelRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);
        label.text = "";
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                body = player.GetComponent<CharacterController>();
                interactor = player.GetComponent<PlayerInteractor>();
            }
        }
        var point = body != null && body.enabled ? body.bounds.center : player != null ? player.transform.position : Vector3.zero;
        PlayerHidden = player != null && player.isActiveAndEnabled && HidingSpot.IsHidden(point);

        HiddenButSpotted = false;
        if (PlayerHidden)
            foreach (var npc in NpcBrainsCache())
                if (npc != null && npc.isActiveAndEnabled && (npc.KnowsHiddenSquirrel || npc.SeesSquirrel))
                    HiddenButSpotted = true;

        amount = Mathf.MoveTowards(amount, PlayerHidden ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        var tint = HiddenButSpotted ? spottedTint : hiddenTint;
        shade.color = new Color(tint.r, tint.g, tint.b, tint.a * amount);
        if (PlayerHidden)
        {
            label.text = amount > 0.01f ? (HiddenButSpotted ? "감지됨" : "숨는 중") : "";
            label.color = HiddenButSpotted ? new Color(1f, 0.4f, 0.3f, amount) : new Color(0.85f, 0.92f, 1f, amount);
            return;
        }

        label.text = "";
        if (interactor == null) return;
        if (interactor.IsPushBlocked) label.text = "앞이 막힘";
        else if (interactor.CanShowPushPrompt) label.text = "[E 유지] 밀기";
        label.color = new Color(0.85f, 0.92f, 1f);
    }

    private NpcBrain[] residents;
    private float residentsAt = float.NegativeInfinity;

    private NpcBrain[] NpcBrainsCache()
    {
        if (residents == null || Time.unscaledTime - residentsAt > 2f)
        {
            residents = FindObjectsByType<NpcBrain>(FindObjectsSortMode.None);
            residentsAt = Time.unscaledTime;
        }
        return residents;
    }

    private static Sprite MakeVignette()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HideVignette" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, d));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        texture.SetPixels32(pixels);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
