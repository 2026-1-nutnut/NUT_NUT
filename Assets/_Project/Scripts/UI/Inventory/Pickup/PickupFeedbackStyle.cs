using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Pickup Feedback Style")]
public sealed class PickupFeedbackStyle : ScriptableObject
{
    [SerializeField] private Font font;
    [SerializeField] private Font quickSlotKeyFont;

    public Font Font => font;
    public Font QuickSlotKeyFont => quickSlotKeyFont;
}
