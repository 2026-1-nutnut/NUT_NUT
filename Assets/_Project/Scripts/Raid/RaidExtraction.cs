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
    [SerializeField, Tooltip("Optional front-door cutscenes for extraction and defeat.")]
    private RaidExitCutscene exitCutscene;

    private Vector3 previousPosition;
    private bool transitionRequested;
    private bool exitShotPlaying;
    private bool defeatShotPlaying;
    private PlayerController playerController;
    private GUIStyle promptStyle;

    internal bool HasFrontDoor => frontDoor != null;
    internal bool FrontDoorPassable => frontDoor == null || frontDoor.IsOpened;
    internal Vector3 Outward => transform.forward;
    private bool CanUseExitPoint => isActiveAndEnabled && !HasFrontDoor && !transitionRequested && player != null &&
        (player.position - transform.position).sqrMagnitude <= radius * radius &&
        GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.NightRaid &&
        playerController?.Machine?.Current is not PlayerCapturedState &&
        !TownInputLock.IsLocked && !SettingsController.IsOpen && !DebugPanel_TEMP.BlocksEscape &&
        (inventoryToggle == null || !inventoryToggle.IsVisible);

    private void Awake()
    {
        if (player == null) return;
        playerController = player.GetComponent<PlayerController>();
        previousPosition = player.position;
    }

    internal bool TryOpenForPlayer(Vector3 feet) =>
        CanReachClosedFrontDoor(feet) && frontDoor.TryOpenFrom(feet);

    internal bool CanReachClosedFrontDoor(Vector3 feet)
    {
        Vector3 local = transform.InverseTransformPoint(feet);
        return HasFrontDoor && !frontDoor.IsOpenOrOpening && Mathf.Abs(local.x) <= 0.58f &&
            Mathf.Abs(local.z) <= 0.8f && Mathf.Abs(local.y) <= 0.45f;
    }

    internal bool TryUseExitPoint() => CanUseExitPoint && Keyboard.current?.escapeKey.wasPressedThisFrame != true &&
        TryReturnToTown(RaidEndReason.Extracted);

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !CanUseExitPoint) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                font = promptFont,
                fontSize = 20,
                normal = { textColor = new Color32(255, 247, 224, 255) }
            };
        }

        Rect safeArea = Screen.safeArea;
        float width = Mathf.Clamp(safeArea.width - 32f, 1f, 300f);
        float top = Mathf.Max(Screen.height - safeArea.yMax, Screen.height - safeArea.yMin - 200f);
        var rect = new Rect(safeArea.center.x - width * .5f, top, width, 42f);
        Color previousColor = GUI.color;
        GUI.color = new Color32(32, 41, 32, 238);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        string key = KeyboardBindings.Current.ShortLabel(KeyboardAction.UseItem);
        GUI.Label(rect, promptFont != null ? $"[{key}] 마을로 돌아가기" : $"[{key}] Return to town", promptStyle);
        GUI.color = previousColor;
    }

    private void LateUpdate()
    {
        if (player == null || !HasFrontDoor) return;
        Vector3 currentPosition = player.position;
        Vector3 inside = transform.InverseTransformPoint(previousPosition);
        Vector3 outside = transform.InverseTransformPoint(currentPosition);
        previousPosition = currentPosition;

        const float outsidePlane = 0.22f;
        if (transitionRequested || exitShotPlaying || defeatShotPlaying || !frontDoor.IsOpenOrOpening ||
            inside.z > outsidePlane || outside.z <= outsidePlane) return;
        Vector3 crossing = Vector3.Lerp(inside, outside,
            (outsidePlane - inside.z) / (outside.z - inside.z));
        if (Mathf.Abs(crossing.x) > crossingHalfWidth || crossing.y < -0.2f || crossing.y > 1.9f) return;
        if (player.GetComponent<PlayerCaptureResponse>()?.IsCaptured == true) return;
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
