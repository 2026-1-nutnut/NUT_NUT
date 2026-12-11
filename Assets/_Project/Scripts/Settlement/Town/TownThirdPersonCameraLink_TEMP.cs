using System.Reflection;
using UnityEngine;

// TEMP: 마을에서 재웅의 ThirdPersonCamera를 쓸 때, 대화·상점·창고·개조 화면처럼 TownInputLock이 걸린 동안에는
// 카메라를 잠시 꺼서 마우스 시점 회전을 멈추고 커서를 풀어 준다(마을 UI는 마우스로 클릭한다).
// 다시 켤 때 ThirdPersonCamera는 시점을 처음 값으로 되돌리므로, 이전 시점을 이어 가도록 초기화 플래그를 되살린다.
// ThirdPersonCamera에 잠금 연동 API가 생기면 이 스크립트를 지운다. ThirdPersonCamera와 같은 오브젝트에 붙인다.
[RequireComponent(typeof(ThirdPersonCamera))]
[DefaultExecutionOrder(100)]
public class TownThirdPersonCameraLink_TEMP : MonoBehaviour
{
    private const float DialogueReturnSeconds = 0.45f;

    private static readonly FieldInfo InitializedField =
        typeof(ThirdPersonCamera).GetField("initialized", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo SetCharacterHiddenMethod =
        typeof(ThirdPersonCamera).GetMethod("SetCharacterHidden", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo YawField =
        typeof(ThirdPersonCamera).GetField("yaw", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo TargetField =
        typeof(ThirdPersonCamera).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic);

    private ThirdPersonCamera thirdPerson;
    private bool pausedByLock;
    private bool wasInitialized;
    private bool framingEntry;
    private bool facePending; // 다시 잡힌 뒤 시점을 다람쥐 앞쪽으로 돌린다
    private Pose dialogueReturnFrom;
    private float dialogueReturnElapsed;

    internal bool IsReturningFromDialogue { get; private set; }

    private void Awake()
    {
        thirdPerson = GetComponent<ThirdPersonCamera>();
    }

    private void Update()
    {
        // SnapInFrontOfTarget: ThirdPersonCamera가 다람쥐 뒤로 초기화된 다음 프레임에 방향만 180도 돌린다.
        if (facePending && InitializedField != null && (bool)InitializedField.GetValue(thirdPerson))
        {
            facePending = false;
            var target = TargetField?.GetValue(thirdPerson) as Transform;
            if (target != null && YawField != null)
            {
                YawField.SetValue(thirdPerson, Mathf.Repeat(target.eulerAngles.y + 180f, 360f));
            }
        }

        bool locked = TownInputLock.IsCameraLocked;
        if (!locked) framingEntry = false;
        // The title fade and first-day intro can lock input before the first LateUpdate.
        // Keep following the spawn as the player settles onto the bridge during the fade.
        bool followWhileLocked = framingEntry || IsReturningFromDialogue;
        thirdPerson.OrbitInputLocked = locked && followWhileLocked;
        if (locked && !followWhileLocked && thirdPerson.enabled)
        {
            // 끄면 ThirdPersonCamera.OnDisable이 커서를 풀고 카메라는 그 자리에 멈춘다.
            wasInitialized = InitializedField != null && (bool)InitializedField.GetValue(thirdPerson);
            thirdPerson.enabled = false;
            pausedByLock = true;
        }
        else if ((!locked || followWhileLocked) && pausedByLock)
        {
            pausedByLock = false;
            thirdPerson.enabled = true;
            // OnEnable이 initialized를 false로 만들어 시점이 초기화되는 것을 막는다(yaw·pitch·거리는 그대로 남아 있다).
            // 한 번도 초기화되지 않았으면 그대로 두어 ThirdPersonCamera가 직접 초기화하게 한다.
            if (wasInitialized)
            {
                InitializedField.SetValue(thirdPerson, true);
            }
        }
    }

    internal void BeginDialogueReturn()
    {
        dialogueReturnFrom = new Pose(transform.position, transform.rotation);
        dialogueReturnElapsed = 0f;
        IsReturningFromDialogue = true;
    }

    internal void CancelDialogueReturn()
    {
        IsReturningFromDialogue = false;
    }

    private void LateUpdate()
    {
        if (!IsReturningFromDialogue)
        {
            return;
        }

        dialogueReturnElapsed += Time.unscaledDeltaTime;
        if (thirdPerson.enabled)
        {
            // ThirdPersonCamera has already resolved the follow pose and its collisions for this frame.
            // Blend against that pose while the caller still holds the movement and orbit lock.
            float t = Mathf.SmoothStep(0f, 1f, dialogueReturnElapsed / DialogueReturnSeconds);
            transform.SetPositionAndRotation(
                Vector3.Lerp(dialogueReturnFrom.position, transform.position, t),
                Quaternion.Slerp(dialogueReturnFrom.rotation, transform.rotation, t));
        }

        if (dialogueReturnElapsed >= DialogueReturnSeconds)
        {
            IsReturningFromDialogue = false;
        }
    }

    // 순간 이동(스폰 지점 배치) 직후 호출한다. 다음 LateUpdate에서 다람쥐가 보는 방향 뒤로 시점을 다시 잡는다.
    // 잠금으로 카메라가 멈춰 있어도 풀릴 때 이전 시점을 되살리지 않고 새로 잡는다.
    public void SnapBehindTarget()
    {
        CancelDialogueReturn();
        if (thirdPerson == null)
        {
            thirdPerson = GetComponent<ThirdPersonCamera>();
        }

        // 다시 초기화하기 전에 '가까워서 숨김'을 먼저 푼다. 숨긴 채(그림자만)로 초기화하면 ThirdPersonCamera가
        // 그 상태를 원래 그림자 설정으로 기억해, 둥지에서 나온 뒤에도 다람쥐가 계속 안 보인다.
        SetCharacterHiddenMethod?.Invoke(thirdPerson, new object[] { false });

        wasInitialized = false;
        framingEntry = true;
        InitializedField?.SetValue(thirdPerson, false);
    }

    // SnapBehindTarget과 같지만, 카메라가 다람쥐 앞에서 다람쥐(얼굴)를 바라보게 잡는다(기상 연출).
    // 입력이 잠긴 동안(암전 중) 부르면 화면이 밝아지기 전에 자리를 잡는다.
    public void SnapInFrontOfTarget()
    {
        SnapBehindTarget();
        facePending = true;
    }

    private void OnDisable()
    {
        CancelDialogueReturn();
        facePending = false;
        framingEntry = false;
        if (thirdPerson != null) thirdPerson.OrbitInputLocked = false;
        if (pausedByLock && thirdPerson != null)
        {
            pausedByLock = false;
            thirdPerson.enabled = true;
        }
    }
}
