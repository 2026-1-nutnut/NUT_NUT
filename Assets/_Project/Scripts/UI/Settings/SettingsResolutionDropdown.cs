using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SettingsResolutionDropdown : Dropdown
{
    private ScrollRect openList;

    public bool TryDismiss()
    {
        if (openList == null) return false;
        Hide();
        return true;
    }

    protected override GameObject CreateDropdownList(GameObject template)
    {
        var list = base.CreateDropdownList(template);
        openList = list.GetComponent<ScrollRect>();
        StartCoroutine(KeepSelectionVisible(openList));
        return list;
    }

    private static IEnumerator KeepSelectionVisible(ScrollRect scroll)
    {
        GameObject previous = null;
        // Dropdown places its toggles after CreateDropdownList returns.
        yield return null;
        while (scroll != null && scroll.isActiveAndEnabled)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected != previous && selected.transform.parent == scroll.content)
            {
                var item = (RectTransform)selected.transform;
                var viewport = scroll.viewport;
                float top = viewport.InverseTransformPoint(item.TransformPoint(0f, item.rect.yMax, 0f)).y;
                float bottom = viewport.InverseTransformPoint(item.TransformPoint(0f, item.rect.yMin, 0f)).y;
                float offset = Mathf.Min(0f, viewport.rect.yMax - top) + Mathf.Max(0f, viewport.rect.yMin - bottom);
                scroll.content.anchoredPosition += new Vector2(0f, offset);
            }
            previous = selected;
            yield return null;
        }
    }
}
