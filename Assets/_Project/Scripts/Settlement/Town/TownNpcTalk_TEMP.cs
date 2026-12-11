using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 마을 NPC(햄스터, 카피바라)와 대화. E로 말을 걸면 대사를 차례로 보여 준다(TownDialogueBox, 기존 말풍선).
// 첫날 튜토리얼 중에는 tutorialLines, 끝난 뒤 처음 말을 걸면 lines, 그다음부터는 repeatLines(비어 있으면 lines)를 쓴다.
// '처음 말을 걸었는지'는 talkId(비어 있으면 speaker)로 실행 중에만 기억한다(씬을 다시 열어도 유지, 저장 파일에는 없음).
// 튜토리얼이 끝난 뒤 대화를 마치면: unlocksFishingAndTrees면 낚시·나무 털기를 열고, wardrobeAfterTalk가 있으면 꾸미기 화면을 연다.
// 대화 동안 TownInputLock을 건다. 튜토리얼 청설모 대화처럼 다람쥐가 NPC 정면 앞(talkDistance)까지 걸어가 마주 서고,
// 카메라는 부드럽게 옮겨 간다: OverShoulder = 다람쥐 어깨 너머로 NPC 정면, Side = 둘을 옆에서(cameraPoint가 있으면 그 자리).
// 대화가 끝나면 원래 시점으로 돌아간다.
public class TownNpcTalk_TEMP : MonoBehaviour
{
    [SerializeField] private TownInteractable point;
    [SerializeField] private string speaker;
    [Tooltip("첫날 튜토리얼 중 대사.")]
    [SerializeField, TextArea] private string[] tutorialLines = { };
    [Tooltip("튜토리얼이 끝난 뒤 처음 말을 걸 때 대사.")]
    [SerializeField, TextArea] private string[] lines = { };
    [Tooltip("그다음부터 말을 걸 때 대사. 비어 있으면 lines를 다시 쓴다.")]
    [SerializeField, TextArea] private string[] repeatLines = { };
    [Tooltip("처음 대화 여부를 기억할 이름. 비어 있으면 speaker를 쓴다.")]
    [SerializeField] private string talkId;

    [Header("튜토리얼이 끝난 뒤 대화를 마치면")]
    [Tooltip("낚시와 나무 털기를 연다(햄스터).")]
    [SerializeField] private bool unlocksFishingAndTrees;
    [Tooltip("꾸미기 화면을 연다(카피바라).")]
    [SerializeField] private WardrobeController wardrobeAfterTalk;

    public enum ShotStyle
    {
        OverShoulder,
        Side
    }

    [Header("카메라")]
    [SerializeField] private bool moveCamera = true;
    [SerializeField] private ShotStyle cameraStyle = ShotStyle.OverShoulder;
    [Tooltip("비워 두면 cameraStyle에 맞춰 자리를 자동으로 잡는다.")]
    [SerializeField] private Transform cameraPoint;
    [Tooltip("다람쥐가 NPC 정면 앞 이 거리(m)까지 걸어가 마주 선다. 0이면 그 자리에서 돌아서기만 한다.")]
    [SerializeField, Min(0f)] private float talkDistance = 1.8f;
    [SerializeField, Min(0f)] private float cameraMoveSeconds = 1.2f;

    [SerializeField] private int sortingOrder = 11;
    [SerializeField, Min(0f)] private float jumpBlockAfterTalk = 0.5f;

    private GameObject canvasObject;
    private TownDialogueBox box;
    private Coroutine talk;
    private bool holdsLock;

    private Camera shotCamera;
    private TownThirdPersonCameraLink_TEMP cameraReturn;
    private Pose shotFrom;
    private Pose shotTo;
    private float shotElapsed;
    private TownPlayerTemp movingPlayer;
    private Animator playerAnimator;
    private Vector3 playerFromPosition;
    private Vector3 playerToPosition;
    private Quaternion playerFrom;
    private Quaternion playerTo;
    private bool playerWalking;
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private static readonly HashSet<string> talkedAfterTutorial = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState() => talkedAfterTutorial.Clear();

    private string TalkKey => string.IsNullOrEmpty(talkId) ? speaker : talkId;

    private void Start()
    {
        string activity = unlocksFishingAndTrees ? "낚시, 채집" :
            wardrobeAfterTalk != null ? "치장" : "대화";
        TownNpcMarker.Create(transform, speaker, activity,
            () => this != null && isActiveAndEnabled && point != null && point.isActiveAndEnabled);
    }

    private void OnEnable()
    {
        if (point != null)
        {
            point.OnInteracted += HandleInteracted;
        }
    }

    private void OnDisable()
    {
        if (point != null)
        {
            point.OnInteracted -= HandleInteracted;
        }

        if (talk != null)
        {
            StopCoroutine(talk);
            talk = null;
        }

        if (box != null)
        {
            box.HideAll();
        }

        EndShot();
        if (cameraReturn != null)
        {
            cameraReturn.CancelDialogueReturn();
            cameraReturn = null;
        }
        ReleaseLock();
    }

    private void LateUpdate()
    {
        if (shotCamera == null && movingPlayer == null)
        {
            return;
        }

        shotElapsed += Time.deltaTime;
        float t = cameraMoveSeconds > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shotElapsed / cameraMoveSeconds)) : 1f;
        if (shotCamera != null)
        {
            shotCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(shotFrom.position, shotTo.position, t),
                Quaternion.Slerp(shotFrom.rotation, shotTo.rotation, t));
        }

        if (movingPlayer != null && shotElapsed <= cameraMoveSeconds + Time.deltaTime)
        {
            float walk = cameraMoveSeconds > 0f ? Mathf.Clamp01(shotElapsed / cameraMoveSeconds) : 1f;
            movingPlayer.Teleport(Vector3.Lerp(playerFromPosition, playerToPosition, walk),
                Quaternion.Slerp(playerFrom, playerTo, Mathf.Clamp01(walk * 1.5f)));
            playerWalking = walk < 1f && (playerToPosition - playerFromPosition).sqrMagnitude > 0.01f;
            if (playerAnimator != null)
            {
                // 순간 이동으로 옮기면 속도가 0이라 걷기 애니메이션이 꺼지므로 걷는 동안은 켜 둔다(튜토리얼과 같은 방식).
                playerAnimator.SetBool(IsMovingHash, playerWalking);
            }
        }
    }

    // 다람쥐를 NPC 정면 앞으로 걸어가게 하고, 카메라를 대화 시점으로 옮기기 시작한다.
    // 입력이 잠겨 있는 동안 3인칭 카메라는 꺼져 있다(TownThirdPersonCameraLink_TEMP).
    private void BeginShot()
    {
        shotCamera = null;
        movingPlayer = null;
        shotElapsed = 0f;
        Camera main = Camera.main;
        TownPlayerTemp player = FindFirstObjectByType<TownPlayerTemp>();

        // NPC 발 위치와 키(렌더러 범위), 정면.
        Vector3 npc = transform.position;
        float npcHeight = 1.5f;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            npc = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            npcHeight = Mathf.Max(0.5f, bounds.size.y);
        }

        Vector3 npcFront = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        npcFront = npcFront.sqrMagnitude > 0.01f ? npcFront.normalized : Vector3.forward;

        // 다람쥐가 설 자리: NPC 정면 앞 talkDistance. 높이는 지금 다람쥐가 땅 위에 떠 있는 만큼을 유지한다.
        Vector3 stand = npc + npcFront * Mathf.Max(talkDistance, 1f);
        if (player != null)
        {
            Vector3 current = player.transform.position;
            stand = current;
            if (talkDistance > 0f)
            {
                float lift = current.y - GroundY(current, current.y - 1f);
                Vector3 spot = npc + npcFront * talkDistance;
                stand = new Vector3(spot.x, GroundY(spot, npc.y) + lift, spot.z);
            }

            Vector3 face = Vector3.ProjectOnPlane(npc - stand, Vector3.up);
            movingPlayer = player;
            playerAnimator = player.GetComponentInChildren<Animator>();
            playerFromPosition = current;
            playerToPosition = stand;
            playerFrom = player.transform.rotation;
            playerTo = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face.normalized, Vector3.up) : playerFrom;
        }

        if (!moveCamera || main == null)
        {
            return;
        }

        if (cameraPoint != null)
        {
            shotTo = new Pose(cameraPoint.position, cameraPoint.rotation);
        }
        else
        {
            Vector3 feet = new Vector3(stand.x, npc.y, stand.z);
            Vector3 dir = Vector3.ProjectOnPlane(npc - feet, Vector3.up);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : -npcFront;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 eye;
            Vector3 look;
            if (cameraStyle == ShotStyle.Side)
            {
                // 둘을 옆에서: 다람쥐와 NPC 사이 가운데를 옆에서 본다.
                Vector3 middle = Vector3.Lerp(feet, npc, 0.5f);
                float span = Vector3.Distance(feet, npc) + npcHeight;
                look = middle + Vector3.up * (npcHeight * 0.55f);
                eye = look + right * Mathf.Max(3f, span * 1.6f) + Vector3.up * 0.35f;
            }
            else
            {
                // 다람쥐 어깨 너머로 NPC 정면(얼굴).
                look = npc + Vector3.up * (npcHeight * 0.65f);
                eye = feet - dir * 2.2f + right * 0.9f + Vector3.up * (npcHeight * 0.8f + 0.45f);
            }

            shotTo = new Pose(eye, Quaternion.LookRotation(look - eye, Vector3.up));
        }

        shotCamera = main;
        shotFrom = new Pose(main.transform.position, main.transform.rotation);
    }

    // 그 자리 바로 위에서 아래로 쏴서 땅 높이를 얻는다(NPC·다람쥐·트리거는 무시). 못 찾으면 fallback.
    private float GroundY(Vector3 at, float fallback)
    {
        float best = float.PositiveInfinity;
        float y = fallback;
        foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<TownPlayerTemp>() != null || hit.distance >= best)
            {
                continue;
            }

            best = hit.distance;
            y = hit.point.y;
        }

        return y;
    }

    // 정상 종료 시에는 현재 구도를 복귀의 시작점으로 넘긴다. 중단되면 이전 구도를 즉시 복원한다.
    private void EndShot(bool restoreCamera = true)
    {
        if (restoreCamera && shotCamera != null)
        {
            shotCamera.transform.SetPositionAndRotation(shotFrom.position, shotFrom.rotation);
        }

        if (movingPlayer != null)
        {
            movingPlayer.Teleport(playerToPosition, playerTo);
            if (playerAnimator != null && playerWalking)
            {
                playerAnimator.SetBool(IsMovingHash, false);
            }
        }

        shotCamera = null;
        movingPlayer = null;
        playerWalking = false;
    }

    private void HandleInteracted(TownInteractable _)
    {
        if (talk != null || TownInputLock.IsLocked)
        {
            return;
        }

        talk = StartCoroutine(Talk());
    }

    private IEnumerator Talk()
    {
        bool tutorial = TownTutorialDay1.InProgress;
        string[] script;
        if (tutorial)
        {
            script = tutorialLines;
        }
        else if (talkedAfterTutorial.Add(TalkKey) || repeatLines == null || repeatLines.Length == 0)
        {
            script = lines; // 튜토리얼 뒤 첫 대화
        }
        else
        {
            script = repeatLines;
        }

        holdsLock = true;
        TownInputLock.Lock();
        EnsureUi();

        // 다람쥐가 걸어가 마주 서고 카메라가 다 옮겨 간 뒤 대사를 시작한다.
        BeginShot();
        while ((shotCamera != null || movingPlayer != null) && shotElapsed < cameraMoveSeconds)
        {
            yield return null;
        }

        canvasObject.SetActive(true);
        if (script != null)
        {
            foreach (string line in script)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    yield return box.Say(speaker, line);
                }
            }
        }

        box.HideAll();
        canvasObject.SetActive(false);
        bool blendBack = shotCamera != null && shotCamera.TryGetComponent(out cameraReturn) && cameraReturn.isActiveAndEnabled;
        EndShot(restoreCamera: !blendBack);
        if (blendBack)
        {
            cameraReturn.BeginDialogueReturn();
            while (cameraReturn != null && cameraReturn.IsReturningFromDialogue)
            {
                yield return null;
            }
        }
        cameraReturn = null;
        ReleaseLock();
        TownPlayerTemp.BlockJump(jumpBlockAfterTalk);
        talk = null;

        if (tutorial)
        {
            yield break;
        }

        if (unlocksFishingAndTrees)
        {
            TownUnlocks.UnlockFishingAndTrees();
        }

        if (wardrobeAfterTalk != null)
        {
            wardrobeAfterTalk.Open();
        }
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }

    private void EnsureUi()
    {
        if (canvasObject != null)
        {
            return;
        }

        canvasObject = new GameObject("NpcTalkCanvas_TEMP", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        box = TownDialogueBox.Create(canvasObject.transform);
        box.SkipVisible = false;
        canvasObject.SetActive(false);
    }
}
