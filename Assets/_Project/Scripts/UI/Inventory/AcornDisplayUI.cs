using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

public sealed class AcornDisplayUI : MonoBehaviour
{
    [SerializeField] private Text amountLabel;
    [SerializeField] private bool useSeparateIcon;
    public int DisplayedAcorns { get; private set; }
    public string DisplayText => amountLabel != null ? amountLabel.text : string.Empty;

    public void Refresh(PlayerInventory inventory)
    {
        DisplayedAcorns = inventory != null ? inventory.Acorns : 0;
        if (amountLabel != null)
            amountLabel.text = useSeparateIcon ? DisplayedAcorns.ToString(CultureInfo.InvariantCulture) :
                string.Format(CultureInfo.InvariantCulture, "\U0001F330 {0}", DisplayedAcorns);
    }
}
