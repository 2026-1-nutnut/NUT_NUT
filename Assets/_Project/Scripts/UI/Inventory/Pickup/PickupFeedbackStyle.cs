using UnityEngine;

[CreateAssetMenu(menuName = "NutNut/Pickup Feedback Style")]
public sealed class PickupFeedbackStyle : ScriptableObject
{
    [SerializeField] private Font font;

    public Font Font => font;
}
