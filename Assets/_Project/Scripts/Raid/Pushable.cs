using UnityEngine;

[DisallowMultipleComponent]
public class Pushable : MonoBehaviour
{
    [SerializeField] private float maxSpeed = 2f;
    [SerializeField] private float timeToMaxSpeed = 2f;
    [SerializeField] private float startSpeed = 0.3f;
    [SerializeField] private Rigidbody rb;
    private float currentSpeed = 0f;
    public float CurrentSpeed => currentSpeed;
    Vector3 horizontalVelocity;
    private float pushTime;
    private void Awake(){
        if(rb == null){
            rb = GetComponent<Rigidbody>();
        }
    }

    private void UpdatePushSpeed(float deltaTime)
    {
        pushTime += deltaTime;

        float progress = Mathf.Clamp01(pushTime / timeToMaxSpeed);

        // 시작 속도에서 최대 속도까지 올라갈 전체 폭 중,
        // 최대 속도의 절반에 도달하기까지 채워야 하는 비율
        float halfSpeedRatio = (maxSpeed * 0.5f - startSpeed)
                            / (maxSpeed - startSpeed);

        float exponent = Mathf.Log(halfSpeedRatio) / Mathf.Log(0.7f);
        float speedRatio = Mathf.Pow(progress, exponent);

        currentSpeed = Mathf.Lerp(startSpeed, maxSpeed, speedRatio);
    }

    public void ResetSpeed(){
        currentSpeed = startSpeed;
        pushTime = 0f;
    }

    public void Move(Vector3 pushDirection, float deltaTime){
        UpdatePushSpeed(deltaTime);
        horizontalVelocity = pushDirection * currentSpeed;
        rb.linearVelocity = new Vector3(
        horizontalVelocity.x,
        rb.linearVelocity.y, // 중력·낙하에 의한 수직 속도 유지
        horizontalVelocity.z
        );
    }
}
