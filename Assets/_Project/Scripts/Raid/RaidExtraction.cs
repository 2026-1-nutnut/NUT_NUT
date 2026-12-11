using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class RaidExtraction : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private InventoryToggle inventoryToggle;
    [SerializeField] private Font promptFont;
    [SerializeField, Min(0.1f)] private float radius = 1.5f;
    [SerializeField] private RaidDoor frontDoor;
    [SerializeField, Min(0.1f)] private float crossingHalfWidth = 0.48f;
    [SerializeField, Tooltip("Optional open window. Its local +Z points out of the house.")]
    private BoxCollider openWindow;
    [SerializeField, Tooltip("Optional front-door cutscenes for extraction and defeat.")]
    private RaidExitCutscene exitCutscene;

    private Vector3 previousPosition;
    private bool transitionRequested;
    private bool exitShotPlaying;
    private bool defeatShotPlaying;
    private PlayerController playerController;
    private InteractionPrompt doorPrompt;
    private static RaidExtraction returnDialog;
    private static TitleScreenFade houseEntryFade;
    private Coroutine houseEntryRoutine;
    private Canvas returnCanvas;
    private BoxCollider entryWindowBarrier;
    internal static bool ChoosingReturn => returnDialog != null;
    internal static bool BlocksPlayerInput => ChoosingReturn || houseEntryFade != null;
    internal bool EnteredHouse { get; private set; }
    private float entryTime;
    internal float EntryTime => entryTime;

    private void Start()
    {
        if (!HasFrontDoor || player == null) return;
        frontDoor.PrepareEntryDoor();
        if (openWindow != null)
        {
            var gate = new GameObject("Window before first entry");
            gate.transform.SetParent(openWindow.transform, false);
            entryWindowBarrier = gate.AddComponent<BoxCollider>();
            entryWindowBarrier.center = openWindow.center;
            entryWindowBarrier.size = openWindow.size;
        }
        PlaceAtDoor(5f);
    }

    private void PlaceAtDoor(float distance)
    {
        var feet = transform.position + transform.forward * distance;
        if (Physics.Raycast(feet + Vector3.up * .65f, Vector3.down, out var hit, 1.65f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            feet.y = hit.point.y;
        var controller = player.GetComponent<CharacterController>();
        var offset = player.position - playerController.FeetPosition;
        controller.enabled = false;
        player.SetPositionAndRotation(feet + offset + Vector3.up * .035f,
            Quaternion.LookRotation(distance > 1f || distance < 0 ? -Outward : Outward));
        controller.enabled = true;
        Physics.SyncTransforms();
        previousPosition = player.position;
    }

    private void OnDisable()
    {
        if (houseEntryRoutine != null)
        {
            StopCoroutine(houseEntryRoutine);
            houseEntryRoutine = null;
            if (houseEntryFade != null) houseEntryFade.Cancel();
            houseEntryFade = null;
        }
        doorPrompt?.Hide();
        if (returnDialog == this) HideReturnDialog();
    }

    internal bool HasFrontDoor => frontDoor != null;
    internal Vector3 Outward => transform.forward;
    private bool CanOfferInteraction => isActiveAndEnabled && !transitionRequested &&
        !exitShotPlaying && !defeatShotPlaying && player != null &&
        GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.NightRaid &&
        playerController?.Machine?.Current is not PlayerCapturedState &&
        !TownInputLock.IsLocked && !SettingsController.IsOpen && !DebugPanel_TEMP.BlocksEscape &&
        (inventoryToggle == null || !inventoryToggle.IsVisible);
    private bool CanUseExitPoint => !HasFrontDoor && CanOfferInteraction &&
        (player.position - transform.position).sqrMagnitude <= radius * radius;

    private void Awake()
    {
        if (player == null) return;
        playerController = player.GetComponent<PlayerController>();
        previousPosition = player.position;
    }

    internal bool TryOpenForPlayer(Vector3 feet)
    {
        if (!CanOfferInteraction || ChoosingReturn || !CanReachClosedFrontDoor(feet)) return false;
        if (transform.InverseTransformPoint(feet).z >= 0)
        {
            houseEntryRoutine = StartCoroutine(EnterHouse());
        }
        else
        {
            PlaceAtDoor(.95f);
            ShowReturnDialog();
        }
        return true;
    }

    private IEnumerator EnterHouse()
    {
        var fade = houseEntryFade = TitleScreenFade.Begin();
        doorPrompt?.Hide();
        yield return fade.DipToBlack(.2f);

        if (player != null && playerController?.Machine?.Current is not PlayerCapturedState)
        {
            PlaceAtDoor(-.95f);
            if (!EnteredHouse)
            {
                EnteredHouse = true;
                entryTime = Time.time;
                if (entryWindowBarrier != null) entryWindowBarrier.enabled = false;
            }
        }

        fade.Reveal();
        while (fade != null) yield return null;
        houseEntryFade = null;
        houseEntryRoutine = null;
    }

    internal bool CanReachClosedFrontDoor(Vector3 feet)
    {
        Vector3 local = transform.InverseTransformPoint(feet);
        return HasFrontDoor && Mathf.Abs(local.x) <= crossingHalfWidth + .1f &&
            Mathf.Abs(local.z) <= 1.15f && Mathf.Abs(local.y) <= 0.45f;
    }

    internal bool TryUseExitPoint() => CanUseExitPoint && Keyboard.current?.escapeKey.wasPressedThisFrame != true &&
        TryReturnToTown(RaidEndReason.Extracted);

    private void UpdateDoorPrompt()
    {
        bool atDoor = HasFrontDoor && CanOfferInteraction && CanReachClosedFrontDoor(player.position);
        if (ChoosingReturn || (!atDoor && !CanUseExitPoint))
        {
            doorPrompt?.Hide();
            return;
        }

        doorPrompt ??= new InteractionPrompt(transform, 22, UsePrompt);
        string caption = atDoor
            ? (transform.InverseTransformPoint(player.position).z >= 0 ? "집에 들어가기" : "집 밖으로 나가기")
            : "마을로 돌아가기";
        doorPrompt.Show(caption, atDoor ? KeyboardAction.Interact : KeyboardAction.UseItem,
            inventoryToggle != null ? inventoryToggle.QuickBarClearance : 0f);
    }

    private void UsePrompt()
    {
        if (ChoosingReturn || !CanOfferInteraction) return;
        if (HasFrontDoor) TryOpenForPlayer(player.position);
        else TryUseExitPoint();
    }

    private void ShowReturnDialog()
    {
        if (returnCanvas == null)
        {
            var root = new GameObject("Raid Return Dialog", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            root.transform.SetParent(transform, false);
            returnCanvas = root.GetComponent<Canvas>();
            returnCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            returnCanvas.sortingOrder = 500;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var plate = DialogRect("Return question", root.transform, Vector2.zero, new Vector2(320, 128));
            plate.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(52, 42, 35, 248);
            DialogLabel(plate, "마을로 돌아갈까?", new Vector2(0, 27), new Vector2(300, 52));
            DialogButton(plate, "Yes", -69, true);
            DialogButton(plate, "No", 69, false);
        }
        returnCanvas.gameObject.SetActive(true);
        returnDialog = this;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private static RectTransform DialogRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void DialogLabel(RectTransform parent, string caption, Vector2 position, Vector2 size)
    {
        var text = DialogRect(caption, parent, position, size).gameObject.AddComponent<UnityEngine.UI.Text>();
        text.text = caption;
        text.font = promptFont != null ? promptFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 22;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
    }

    private void DialogButton(RectTransform parent, string caption, float x, bool leave)
    {
        var rect = DialogRect(caption, parent, new Vector2(x, -27), new Vector2(124, 42));
        var face = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        face.color = new Color32(132, 93, 63, 255);
        var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() => ChooseReturn(leave));
        DialogLabel(rect, caption, Vector2.zero, rect.sizeDelta);
    }

    private void HideReturnDialog()
    {
        returnDialog = null;
        if (returnCanvas != null) returnCanvas.gameObject.SetActive(false);
    }

    private void ChooseReturn(bool leave)
    {
        if (returnDialog != this || (leave && !CanStartTransition())) return;
        HideReturnDialog();
        if (leave) BeginExit();
    }

    private void LateUpdate()
    {
        UpdateDoorPrompt();
        if (player == null) return;
        if (returnDialog == this && Keyboard.current != null)
        {
            if (Keyboard.current.yKey.wasPressedThisFrame) ChooseReturn(true);
            else if (Keyboard.current.nKey.wasPressedThisFrame) ChooseReturn(false);
        }
        Vector3 currentPosition = player.position;
        Vector3 previous = previousPosition;
        previousPosition = currentPosition;

        if (transitionRequested || exitShotPlaying || defeatShotPlaying || houseEntryRoutine != null) return;
        if (HasFrontDoor && currentPosition.y < transform.position.y - 4f &&
            player.GetComponent<PlayerCaptureResponse>()?.IsCaptured != true)
        {
            PlaceAtDoor(5f);
            return;
        }
        bool throughWindow = openWindow != null && CrossedOutward(openWindow.transform,
            new Bounds(openWindow.center, openWindow.size), previous, currentPosition);
        if (throughWindow && EnteredHouse && player.GetComponent<PlayerCaptureResponse>()?.IsCaptured != true)
            ShowReturnDialog();
    }

    private void BeginExit()
    {
        if (exitCutscene != null && CanStartTransition())
        {
            exitShotPlaying = exitCutscene.TryPlay(() =>
            {
                if (!TryReturnToTown(RaidEndReason.Extracted, onFailure: RecoverExitShot,
                        fadeDuration: exitCutscene.FadeDuration))
                    RecoverExitShot();
            });
            if (exitShotPlaying) return;
        }
        TryReturnToTown(RaidEndReason.Extracted);
    }

    private static bool CrossedOutward(Transform frame, Bounds opening, Vector3 from, Vector3 to)
    {
        Vector3 a = frame.InverseTransformPoint(from);
        Vector3 b = frame.InverseTransformPoint(to);
        float plane = opening.max.z;
        if (a.z > plane || b.z <= plane) return false;
        Vector3 crossing = Vector3.Lerp(a, b, (plane - a.z) / (b.z - a.z));
        return crossing.x >= opening.min.x && crossing.x <= opening.max.x &&
               crossing.y >= opening.min.y && crossing.y <= opening.max.y;
    }

    private void RecoverExitShot()
    {
        exitShotPlaying = false;
        exitCutscene?.Cancel();
        previousPosition = player.position;
    }

    internal bool TryPlayDefeat(NpcBrain captor, PlayerCaptureResponse capture, Action discard, Action recover,
        float fallbackFade)
    {
        if (exitShotPlaying || defeatShotPlaying || transitionRequested || !CanStartTransition()) return false;
        if (exitCutscene != null)
        {
            void Recover()
            {
                defeatShotPlaying = false;
                exitCutscene.Cancel();
                previousPosition = player.position;
                recover();
            }

            defeatShotPlaying = exitCutscene.TryPlayDefeat(captor, capture, () =>
            {
                if (!TryReturnToTown(RaidEndReason.Caught, discard, Recover, exitCutscene.FadeDuration))
                    Recover();
            }, Recover);
            if (defeatShotPlaying) return true;
        }
        return TryReturnToTown(RaidEndReason.Caught, discard, recover, fallbackFade);
    }

    // Same preconditions TryReturnToTown checks, so the getaway shot only starts when the return can follow it.
    private bool CanStartTransition()
    {
        var manager = GameManager.Instance;
        return !TitleScreenFade.IsActive && manager != null && manager.CurrentPhase == DayPhase.NightRaid &&
            FindFirstObjectByType<SceneLoader>() != null;
    }

    internal bool TryReturnToTown(RaidEndReason reason, Action onRequested = null, Action onFailure = null,
        float fadeDuration = TitleScreenFade.DefaultDipDuration)
    {
        if (transitionRequested) return true;
        if (exitShotPlaying && reason != RaidEndReason.Extracted) return false;
        if (defeatShotPlaying && reason != RaidEndReason.Caught) return false;
        var manager = GameManager.Instance;
        var loader = FindFirstObjectByType<SceneLoader>();
        if (TitleScreenFade.IsActive || manager == null || loader == null ||
            manager.CurrentPhase != DayPhase.NightRaid) return false;

        if (returnDialog == this) HideReturnDialog();
        transitionRequested = true;
        StartCoroutine(ReturnToTown(manager, loader, reason, onRequested, onFailure, fadeDuration));
        return true;
    }

    private IEnumerator ReturnToTown(GameManager manager, SceneLoader loader, RaidEndReason reason,
        Action onRequested, Action onFailure, float fadeDuration)
    {
        var fade = TitleScreenFade.Begin();
        yield return fade.DipToBlack(fadeDuration);
        fade.LoadAndReveal(loader, () => manager != null && manager.CurrentPhase == DayPhase.NightRaid &&
            manager.EndRaid(reason), onRequested, () =>
            {
                transitionRequested = false;
                onFailure?.Invoke();
            });
    }
}
