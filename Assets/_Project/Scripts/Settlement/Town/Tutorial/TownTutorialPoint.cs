using UnityEngine;

// 튜토리얼 연출 지점 표시용. 씬 뷰에서만 보이는 기즈모를 그린다(게임에는 영향 없음).
// - Player: 서는 위치(바닥)와 바라보는 방향.
// - Camera: 카메라 위치와 보는 방향(시야 사각뿔).
public class TownTutorialPoint : MonoBehaviour
{
    public enum Kind
    {
        Player,
        Camera
    }

    [SerializeField] private Kind kind = Kind.Player;
    [SerializeField] private Color color = new Color(1f, 0.85f, 0.2f, 1f);
    [Tooltip("Camera일 때 사각뿔로 그릴 시야각(도). 실제 카메라 시야각은 바꾸지 않는다.")]
    [SerializeField, Range(10f, 120f)] private float previewFieldOfView = 50f;

    private void OnDrawGizmos()
    {
        Gizmos.color = color;
        if (kind == Kind.Player)
        {
            Vector3 foot = transform.position;
            Gizmos.DrawWireSphere(foot + Vector3.up * 0.05f, 0.35f);
            Gizmos.DrawLine(foot, foot + Vector3.up * 1.1f);
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 chest = foot + Vector3.up * 0.6f;
            Gizmos.DrawLine(chest, chest + forward * 1.2f);
            Gizmos.DrawSphere(chest + forward * 1.2f, 0.06f);
            return;
        }

        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawFrustum(Vector3.zero, previewFieldOfView, 4f, 0.2f, 16f / 9f);
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one * 0.25f);
        Gizmos.matrix = previous;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 6f);
    }
}
