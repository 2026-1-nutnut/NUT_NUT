using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 개조(강화)에 성공하면 카메라를 둥지 안 시점으로 순간 이동해 연기를 보여 주고,
// 페이드 아웃 → 원래(대화하던) 카메라 위치로 되돌림 → 페이드 인 순서로 연출한다.
// 연출 동안 TownInputLock을 한 번 건다. 잠금이 걸려 있으면 TownThirdPersonCameraLink_TEMP가 ThirdPersonCamera를 꺼 두므로
// 이 스크립트가 카메라 Transform을 직접 옮기고, 끝나면 처음 위치·회전으로 되돌린 뒤 잠금을 푼다.
// 연기 시작과 크기 변경은 NestAppearanceController가 그대로 한다(개조 화면이 닫히는 프레임에 연기가 시작된다).
public class RenovationCutscene_TEMP : MonoBehaviour
{
    [SerializeField] private RenovationController renovation;
    [Tooltip("움직일 카메라(Main Camera).")]
    [SerializeField] private Transform cameraTransform;
    [Tooltip("연기를 볼 카메라 위치·방향. Scene 뷰에서 옮겨 조정한다.")]
    [SerializeField] private Transform nestViewPoint;
    [Tooltip("선택: 연출 동안 숨길 둥지 앞벽·지붕 묶음과, 그것을 켜고 끄는 RoofHideZone_TEMP(연출 동안 잠시 끈다). " +
             "시점이 둥지 안쪽이면 비워 둔다(앞벽을 숨기면 옆벽 모서리와 문 쪽이 뚫려 보인다). 시점이 앞벽 바깥일 때만 넣는다.")]
    [SerializeField] private GameObject hideDuringView;
    [SerializeField] private RoofHideZone_TEMP roofHideZone;

    [Header("시간(초)")]
    [Tooltip("둥지 시점에서 연기를 보는 시간.")]
    [SerializeField, Min(0f)] private float viewSeconds = 2.5f;
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.5f;
    [Tooltip("검은 화면을 유지하는 시간(이 동안 카메라를 되돌린다).")]
    [SerializeField, Min(0f)] private float blackSeconds = 0.2f;
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.5f;
    [SerializeField] private Color fadeColor = Color.black;

    private Coroutine routine;
    private bool holdsLock;
    private GameObject fadeCanvas;
    private Image fadeImage;
    private bool restorePending;
    private Vector3 savedPosition;
    private Quaternion savedRotation;
    private bool hideZoneWasEnabled;

    public bool IsPlaying => routine != null;

    private void OnEnable()
    {
        if (renovation != null)
        {
            renovation.OnUpgradePurchased += HandlePurchased;
        }
    }

    private void OnDisable()
    {
        if (renovation != null)
        {
            renovation.OnUpgradePurchased -= HandlePurchased;
        }

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        RestoreScene();
        SetFade(0f);
        ReleaseLock();
    }

    private void OnDestroy()
    {
        if (fadeCanvas != null)
        {
            Destroy(fadeCanvas);
        }
    }

    private void HandlePurchased(string _)
    {
        if (routine != null || cameraTransform == null || nestViewPoint == null)
        {
            return;
        }

        // 개조 화면이 잠금을 풀기 전에 걸어 둬서, 화면이 닫히는 순간 조작·카메라가 풀리지 않게 한다.
        AcquireLock();
        routine = StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        // 구매 뒤 프리징이 끝나고 개조 화면이 닫힐 때까지 기다린다. 이 프레임에 NestAppearanceController가 연기를 시작한다.
        while (renovation != null && renovation.IsOpen)
        {
            yield return null;
        }

        savedPosition = cameraTransform.position;
        savedRotation = cameraTransform.rotation;
        restorePending = true;
        cameraTransform.SetPositionAndRotation(nestViewPoint.position, nestViewPoint.rotation);

        if (roofHideZone != null)
        {
            hideZoneWasEnabled = roofHideZone.enabled;
            roofHideZone.enabled = false;
        }

        if (hideDuringView != null)
        {
            hideDuringView.SetActive(false);
        }

        yield return new WaitForSeconds(viewSeconds);

        yield return Fade(0f, 1f, fadeOutSeconds);
        RestoreScene();
        if (blackSeconds > 0f)
        {
            yield return new WaitForSeconds(blackSeconds);
        }

        yield return Fade(1f, 0f, fadeInSeconds);
        routine = null;
        ReleaseLock();
    }

    // 카메라를 처음 위치로, 숨긴 앞벽·지붕은 RoofHideZone_TEMP가 다시 정하도록 되돌린다.
    private void RestoreScene()
    {
        if (!restorePending)
        {
            return;
        }

        restorePending = false;
        if (cameraTransform != null)
        {
            cameraTransform.SetPositionAndRotation(savedPosition, savedRotation);
        }

        if (hideDuringView != null)
        {
            hideDuringView.SetActive(true);
        }

        if (roofHideZone != null)
        {
            roofHideZone.enabled = hideZoneWasEnabled;
        }
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        if (seconds <= 0f)
        {
            SetFade(to);
            yield break;
        }

        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }

        SetFade(to);
    }

    private void SetFade(float alpha)
    {
        if (alpha <= 0f && fadeCanvas == null)
        {
            return;
        }

        EnsureFadeUi();
        Color c = fadeColor;
        c.a = alpha;
        fadeImage.color = c;
        fadeCanvas.SetActive(alpha > 0f);
    }

    private void EnsureFadeUi()
    {
        if (fadeCanvas != null)
        {
            return;
        }

        fadeCanvas = new GameObject("RenovationFadeCanvas_TEMP", typeof(Canvas), typeof(CanvasScaler));
        var canvas = fadeCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        var imageObject = new GameObject("Fade", typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(fadeCanvas.transform, false);
        var rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        fadeImage = imageObject.GetComponent<Image>();
        fadeImage.raycastTarget = true; // 페이드 중에는 UI 클릭을 막는다.
        fadeCanvas.SetActive(false);
    }

    private void AcquireLock()
    {
        if (holdsLock)
        {
            return;
        }

        holdsLock = true;
        TownInputLock.Lock();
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
}
