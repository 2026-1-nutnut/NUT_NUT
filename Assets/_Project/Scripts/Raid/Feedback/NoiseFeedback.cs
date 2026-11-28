using UnityEngine;
using UnityEngine.UI;

// Shows how loud the squirrel's last sound was for the resident, after distance and walls.
// Lives on the ThreatHud object and uses its canvas. Noise has no world-space ripple effect.
[DisallowMultipleComponent, RequireComponent(typeof(ThreatHud))]
public sealed class NoiseFeedback : MonoBehaviour
{
    [SerializeField] private Color checkColor = new Color(1f, 0.84f, 0.4f, 0.45f);
    [SerializeField] private Color runColor = new Color(1f, 0.42f, 0.32f, 0.5f);

    [Header("Meter")]
    [SerializeField] private bool showMeter = true;
    [SerializeField] private Vector2 meterPosition = new Vector2(40f, 150f); // from bottom-left at 1080p
    [SerializeField] private Vector2 meterSize = new Vector2(280f, 14f);
    [SerializeField, Min(0f)] private float meterHold = 0.7f;
    [SerializeField, Min(0.1f)] private float meterFallPerSecond = 3f;

    private NpcBrain resident;

    private RectTransform meterRoot;
    private Image meterFill;
    private RectTransform checkMark, runMark;
    private Text meterLabel;
    private float meterValue;
    private float meterHeldUntil;

    public float MeterValue => meterValue;

    private void Awake()
    {
        if (showMeter) BuildMeter();
    }

    private void OnEnable() => NoiseBus.OnNoise += OnNoise;
    private void OnDisable() => NoiseBus.OnNoise -= OnNoise;

    private void OnNoise(NoiseEvent e)
    {
        if (e.Source == null || e.Loudness <= 0f) return;
        if (resident == null) resident = FindFirstObjectByType<NpcBrain>();
        if (resident == null) return;

        if (e.Source.GetComponent<PlayerController>() == null) return; // only the squirrel's own sounds

        // NpcBrain subscribed to NoiseBus earlier, so LastPerceived already holds what he heard of this one.
        float heard = resident.LastPerceived;
        if (heard >= meterValue || Time.unscaledTime >= meterHeldUntil)
        {
            meterValue = Mathf.Max(meterValue, heard);
            meterHeldUntil = Time.unscaledTime + meterHold;
        }
    }

    private void LateUpdate() => UpdateMeter();

    // ---------------------------------------------------------------- meter
    private void BuildMeter()
    {
        var canvas = GetComponent<Canvas>();
        if (canvas == null) return;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        meterRoot = NewRect("NoiseMeter", transform, meterSize);
        meterRoot.anchorMin = meterRoot.anchorMax = Vector2.zero;
        meterRoot.pivot = Vector2.zero;
        meterRoot.anchoredPosition = meterPosition;
        var back = meterRoot.gameObject.AddComponent<Image>();
        back.color = new Color(0f, 0f, 0f, 0.55f);
        back.raycastTarget = false;

        var fillRect = NewRect("Fill", meterRoot, meterSize);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.sizeDelta = new Vector2(0f, 0f);
        meterFill = fillRect.gameObject.AddComponent<Image>();
        meterFill.raycastTarget = false;

        checkMark = Mark("Check", checkColor);
        runMark = Mark("Run", runColor);

        var labelRect = NewRect("Label", meterRoot, new Vector2(meterSize.x, 22f));
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 4f);
        meterLabel = labelRect.gameObject.AddComponent<Text>();
        meterLabel.font = font;
        meterLabel.fontSize = 16;
        meterLabel.fontStyle = FontStyle.Bold;
        meterLabel.alignment = TextAnchor.LowerLeft;
        meterLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        meterLabel.raycastTarget = false;
        meterLabel.color = Color.white;
        var outline = labelRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    private RectTransform Mark(string name, Color color)
    {
        var rect = NewRect(name, meterRoot, new Vector2(3f, meterSize.y + 8f));
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(color.r, color.g, color.b, 1f);
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private void UpdateMeter()
    {
        if (meterRoot == null) return;
        if (resident == null) resident = FindFirstObjectByType<NpcBrain>();
        meterRoot.gameObject.SetActive(resident != null);
        if (resident == null) return;
        if (Time.unscaledTime >= meterHeldUntil)
            meterValue = Mathf.MoveTowards(meterValue, 0f, meterFallPerSecond * Time.unscaledDeltaTime);

        float check = resident.HearingThreshold, run = resident.RunThreshold;
        float scaleMax = run * 1.25f;
        float t = Mathf.Clamp01(meterValue / scaleMax);
        meterFill.rectTransform.sizeDelta = new Vector2(meterSize.x * t, 0f);
        meterFill.color = meterValue >= run ? runColor : meterValue >= check ? checkColor : new Color(1f, 1f, 1f, 0.85f);
        checkMark.anchoredPosition = new Vector2(meterSize.x * check / scaleMax, 0f);
        runMark.anchoredPosition = new Vector2(meterSize.x * run / scaleMax, 0f);
        meterLabel.text = resident.IsSleeping ? "집주인에게 들린 소리 (자는 중)" : "집주인에게 들린 소리";
    }
}
