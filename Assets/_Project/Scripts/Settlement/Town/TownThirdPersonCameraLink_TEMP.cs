using System.Reflection;
using UnityEngine;

// TEMP: 마을에서 재웅의 ThirdPersonCamera를 쓸 때, 대화·상점·창고·개조 화면처럼 TownInputLock이 걸린 동안에는
// 카메라를 잠시 꺼서 마우스 시점 회전을 멈추고 커서를 풀어 준다(마을 UI는 마우스로 클릭한다).
// 다시 켤 때 ThirdPersonCamera는 시점을 처음 값으로 되돌리므로, 이전 시점을 이어 가도록 초기화 플래그를 되살린다.
// ThirdPersonCamera에 잠금 연동 API가 생기면 이 스크립트를 지운다. ThirdPersonCamera와 같은 오브젝트에 붙인다.
[RequireComponent(typeof(ThirdPersonCamera))]
public class TownThirdPersonCameraLink_TEMP : MonoBehaviour
{
    private static readonly FieldInfo InitializedField =
        typeof(ThirdPersonCamera).GetField("initialized", BindingFlags.Instance | BindingFlags.NonPublic);

    private ThirdPersonCamera thirdPerson;
    private bool pausedByLock;
    private bool wasInitialized;

    private void Awake()
    {
        thirdPerson = GetComponent<ThirdPersonCamera>();
    }

    private void Update()
    {
        bool locked = TownInputLock.IsLocked;
        if (locked && thirdPerson.enabled)
        {
            // 끄면 ThirdPersonCamera.OnDisable이 커서를 풀고 카메라는 그 자리에 멈춘다.
            wasInitialized = InitializedField != null && (bool)InitializedField.GetValue(thirdPerson);
            thirdPerson.enabled = false;
            pausedByLock = true;
        }
        else if (!locked && pausedByLock)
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

    private void OnDisable()
    {
        if (pausedByLock && thirdPerson != null)
        {
            pausedByLock = false;
            thirdPerson.enabled = true;
        }
    }
}
