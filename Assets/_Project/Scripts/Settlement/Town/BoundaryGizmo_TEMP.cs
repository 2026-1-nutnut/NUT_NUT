using UnityEngine;

// TEMP: 마을 경계 투명벽(자식 BoxCollider)을 Scene 뷰에서 선택하지 않아도 보이게 그린다.
// OnDrawGizmos만 쓰므로 Game 뷰와 빌드에는 아무것도 보이지 않는다. 벽 위치·크기는 건드리지 않는다(읽기만 한다).
// 자식을 복제·이동·회전·스케일해도 그 상태를 그대로 그린다.
public class BoundaryGizmo_TEMP : MonoBehaviour
{
    [SerializeField] private bool showGizmos = true;
    [Tooltip("꺼진 벽(비활성 오브젝트·꺼진 콜라이더)도 그린다.")]
    [SerializeField] private bool includeDisabled = true;
    [SerializeField] private Color fillColor = new Color(0.2f, 0.8f, 1f, 0.15f);
    [SerializeField] private Color lineColor = new Color(0.2f, 0.8f, 1f, 0.9f);
    [SerializeField] private Color selectedFillColor = new Color(1f, 0.6f, 0.1f, 0.3f);
    [SerializeField] private Color selectedLineColor = new Color(1f, 0.6f, 0.1f, 1f);

    private void OnDrawGizmos()
    {
        if (!showGizmos)
        {
            return;
        }

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        foreach (BoxCollider box in GetComponentsInChildren<BoxCollider>(includeDisabled))
        {
            if (!includeDisabled && !box.enabled)
            {
                continue;
            }

            bool selected = IsSelected(box.transform);
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.color = selected ? selectedFillColor : fillColor;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = selected ? selectedLineColor : lineColor;
            Gizmos.DrawWireCube(box.center, box.size);
        }

        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }

    private static bool IsSelected(Transform wall)
    {
#if UNITY_EDITOR
        return UnityEditor.Selection.Contains(wall.gameObject);
#else
        return false;
#endif
    }
}
