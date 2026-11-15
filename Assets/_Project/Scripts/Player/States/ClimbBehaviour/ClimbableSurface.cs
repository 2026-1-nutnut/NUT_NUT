using UnityEngine;


[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public class ClimbableSurface : MonoBehaviour
{
    [SerializeField] private BoxCollider boxCollder;
    [SerializeField, Min(0.01f)] private float climbSpeed = 2f;
    [SerializeField, Range(0f, 1f)] private float lateralSpeedRatio = 0.5f;
    [SerializeField, Min(0.01f)] private float mantleDuration = 0.35f;
    [SerializeField, Min(0.01f)] private float jumpOffSpeed = 4f;
    [SerializeField] private Transform topAnchor;

    public BoxCollider BoxCollider => boxCollder;
    public float ClimbSpeed => climbSpeed;
    public float LateralSpeedRatio => lateralSpeedRatio;
    public float MantleDuration => mantleDuration;
    public float JumpOffSpeed => jumpOffSpeed;
    public Transform TopAnchor => topAnchor;
    public float TopY => boxCollder.bounds.max.y;

    private void Awake()
    {
        if (boxCollder == null)
        {
            boxCollder = GetComponent<BoxCollider>();
        }
    }
}
