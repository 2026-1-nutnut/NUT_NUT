using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One daily allowance for the hand-placed trees in the settlement.
internal static class TownTreeHarvest
{
    internal const int DailyLimit = 12;
    private static int day;
    private static int harvested;

    internal static int CountOn(int currentDay) => day == currentDay ? harvested : 0;

    internal static void Restore(int savedDay, int count)
    {
        day = savedDay;
        harvested = count;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => Restore(0, 0);

    internal static bool TryHarvest(int currentDay, int roll, IInventory inventory)
    {
        int count = CountOn(currentDay);
        if (roll != 0 || count >= DailyLimit || inventory == null || inventory.Acorns == int.MaxValue)
            return false;

        // Inventory listeners can capture a checkpoint as soon as the balance changes.
        Restore(currentDay, count + 1);
        inventory.AddAcorns(1);
        return true;
    }
}

public sealed class TownTreeGrove : MonoBehaviour
{
    [SerializeField] private TownInteractor player;
    [SerializeField] private TownFallingLeaves leaves;
    [SerializeField] private Transform acornModel;

    private readonly List<TownInteractable> trees = new List<TownInteractable>();
    private Transform shakingTree;
    private Quaternion restRotation;
    private Transform fallingAcorn;
    private GameManager game;

    private void Awake()
    {
        foreach (Transform tree in transform)
            trees.Add(tree.gameObject.AddComponent<TownInteractable>());
    }

    private void OnEnable()
    {
        foreach (var tree in trees)
        {
            tree.enabled = true;
            tree.OnInteracted += Shake;
        }
    }

    private void Start()
    {
        game = GameManager.Instance;
        if (game != null) game.OnDayChanged += RefreshLabels;
        RefreshLabels(game != null ? game.CurrentDay : 1);
    }

    private void RefreshLabels(int day)
    {
        string label = TownTreeHarvest.CountOn(day) >= TownTreeHarvest.DailyLimit
            ? "나무 흔들기 · 오늘 도토리 소진" : "나무 흔들기";
        foreach (var tree in trees) tree.SetLabel(label);
    }

    private void Shake(TownInteractable point)
    {
        if (shakingTree != null || game == null) return;
        shakingTree = point.transform;
        restRotation = shakingTree.localRotation;
        var renderer = shakingTree.GetComponentInChildren<MeshRenderer>();
        Vector3 basePosition = shakingTree.position;
        float height = renderer != null ? renderer.bounds.max.y - basePosition.y : 2f;
        Vector3 towardsPlayer = Vector3.ProjectOnPlane(player.transform.position - basePosition, Vector3.up).normalized;
        Vector3 branch = basePosition + Vector3.up * Mathf.Max(0.45f, height * 0.8f) + towardsPlayer * 0.25f;
        leaves.EmitShake(branch);

        if (TownTreeHarvest.TryHarvest(game.CurrentDay, Random.Range(0, 5), InventoryProvider.Current))
        {
            fallingAcorn = Instantiate(acornModel, branch, Quaternion.identity, transform);
            fallingAcorn.localScale = Vector3.one * 0.32f;
            RefreshLabels(game.CurrentDay);
        }
        StartCoroutine(Animate(branch, towardsPlayer));
    }

    private IEnumerator Animate(Vector3 branch, Vector3 towardsPlayer)
    {
        const float shakeTime = 0.65f;
        float duration = fallingAcorn != null ? 0.9f : shakeTime;
        Vector3 landing = shakingTree.position + towardsPlayer * 0.75f + Vector3.up * 0.06f;
        Vector3 axis = Vector3.Cross(Vector3.up, towardsPlayer);
        if (axis.sqrMagnitude < 0.01f) axis = Vector3.forward;
        axis = transform.InverseTransformDirection(axis);
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float shake = Mathf.Clamp01(time / shakeTime);
            float angle = 7f * Mathf.Sin(4f * Mathf.PI * shake) * (1f - shake);
            shakingTree.localRotation = Quaternion.AngleAxis(angle, axis) * restRotation;
            if (fallingAcorn != null)
            {
                const float dropTime = 0.60f;
                if (time < dropTime)
                {
                    float t = time / dropTime;
                    fallingAcorn.position = Vector3.Lerp(branch, landing, t * t);
                }
                else
                {
                    float t = (time - dropTime) / (duration - dropTime);
                    fallingAcorn.position = Vector3.Lerp(landing, player.transform.position + Vector3.up * 0.3f, t)
                        + Vector3.up * (1.2f * t * (1f - t));
                }
                fallingAcorn.Rotate(Vector3.forward, 180f * Time.deltaTime);
            }
            yield return null;
        }
        FinishShake();
    }

    private void FinishShake()
    {
        if (shakingTree != null) shakingTree.localRotation = restRotation;
        shakingTree = null;
        if (fallingAcorn != null) Destroy(fallingAcorn.gameObject);
        fallingAcorn = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        FinishShake();
        foreach (var tree in trees)
        {
            if (tree == null) continue;
            tree.OnInteracted -= Shake;
            tree.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (game != null) game.OnDayChanged -= RefreshLabels;
    }
}
