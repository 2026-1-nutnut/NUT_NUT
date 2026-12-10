using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One daily allowance for the hand-placed trees in the settlement.
internal static class TownTreeHarvest
{
    internal const int DailyLimit = 12;
    private static int day;
    private static int harvested;
    private static readonly List<Vector3> uncollected = new List<Vector3>();

    internal static int CountOn(int currentDay) => day == currentDay ? harvested : 0;

    internal static Vector3[] DropsOn(int currentDay) =>
        currentDay == day ? uncollected.ToArray() : System.Array.Empty<Vector3>();

    internal static void Restore(int savedDay, int count, Vector3[] drops = null)
    {
        day = savedDay;
        harvested = count;
        uncollected.Clear();
        if (drops != null) uncollected.AddRange(drops);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => Restore(0, 0);

    internal static bool TryDrop(int currentDay, int roll, Vector3 landing)
    {
        if (roll != 0 || CountOn(currentDay) >= DailyLimit) return false;
        if (day != currentDay) Restore(currentDay, 0);
        harvested++;
        uncollected.Add(landing);
        return true;
    }

    internal static bool TryCollect(int currentDay, Vector3 landing, IInventory inventory, ItemData item)
    {
        if (day != currentDay || inventory == null || item == null || !uncollected.Remove(landing))
            return false;

        // Inventory listeners may save synchronously when the bag accepts the item.
        if (inventory.TryAdd(item)) return true;
        uncollected.Add(landing);
        return false;
    }
}

public sealed class TownTreeGrove : MonoBehaviour
{
    [SerializeField] private TownInteractor player;
    [SerializeField] private TownFallingLeaves leaves;
    [SerializeField] private Transform acornModel;
    [SerializeField] private ItemData acornItem;
    [Header("흔들기 범위")]
    [Tooltip("나무 모양 상자의 수평 크기 배율(작을수록 줄기 가까이 가야 흔들 수 있다).")]
    [SerializeField, Range(0.2f, 1f)] private float reachFootprintScale = 0.6f;
    [Tooltip("그 상자 가장자리에서 닿는 거리(m).")]
    [SerializeField, Min(0.1f)] private float reachRadius = 0.8f;
    [Header("소리")]
    [Tooltip("도토리가 땅에 떨어졌을 때 소리(sfx_acornMagic).")]
    [SerializeField] private AudioClip acornLandSound;
    [SerializeField, Range(0f, 1f)] private float acornLandVolume = 0.8f;
    private AudioSource sfx;

    private readonly List<TownInteractable> trees = new List<TownInteractable>();
    private Transform shakingTree;
    private Quaternion restRotation;
    private Transform fallingAcorn;
    private Vector3 landing;
    private readonly Dictionary<TownInteractable, Vector3> drops = new Dictionary<TownInteractable, Vector3>();
    private GameManager game;

    private void Awake()
    {
        foreach (Transform tree in transform)
        {
            var point = tree.gameObject.AddComponent<TownInteractable>();
            // The weathered trunk variants override the render mesh but can retain the
            // source collision mesh. Include both so the blocking surface is in reach.
            Bounds bounds = tree.GetComponentInChildren<MeshRenderer>().bounds;
            foreach (var collider in tree.GetComponentsInChildren<Collider>())
                if (collider.enabled && !collider.isTrigger) bounds.Encapsulate(collider.bounds);
            bounds.extents = new Vector3(bounds.extents.x * reachFootprintScale, bounds.extents.y, bounds.extents.z * reachFootprintScale);
            point.SetFootprint(bounds);
            point.SetPickupReach(reachRadius, 0f);
            trees.Add(point);
        }
    }

    private void OnEnable()
    {
        foreach (var tree in trees)
        {
            // 햄스터와 이야기해 해금하기 전에는 나무 흔들기 지점을 띄우지 않는다(TownUnlocks).
            tree.enabled = TownUnlocks.FishingAndTrees;
            tree.OnInteracted += Shake;
        }
        TownUnlocks.Changed += HandleUnlocked;
        if (game != null) BindDay();
    }

    private void HandleUnlocked()
    {
        foreach (var tree in trees)
            if (tree != null) tree.enabled = TownUnlocks.FishingAndTrees;
    }

    private void Start()
    {
        game = GameManager.Instance;
        if (game != null) BindDay();
    }

    private void BindDay()
    {
        game.OnDayChanged += OnDayChanged;
        OnDayChanged(game.CurrentDay);
    }

    private void OnDayChanged(int day)
    {
        ClearModels();
        foreach (Vector3 position in TownTreeHarvest.DropsOn(day))
            MakeCollectible(CreateAcorn(position), position);
        RefreshLabels(day);
    }

    private void ClearModels()
    {
        StopAllCoroutines();
        FinishShake();
        foreach (var drop in drops.Keys)
        {
            if (drop == null) continue;
            drop.enabled = false;
            Destroy(drop.gameObject);
        }
        drops.Clear();
    }

    private Transform CreateAcorn(Vector3 position)
    {
        var model = Instantiate(acornModel, position, Quaternion.identity, transform);
        model.localScale = Vector3.one * 0.32f;
        return model;
    }

    private void MakeCollectible(Transform model, Vector3 position)
    {
        model.SetPositionAndRotation(position, Quaternion.identity);
        var point = model.gameObject.AddComponent<TownInteractable>();
        point.SetLabel("도토리 줍기");
        point.SetPickupReach(1.3f, 1f);
        point.OnInteracted += Collect;
        drops.Add(point, position);
    }

    private void Collect(TownInteractable point)
    {
        if (!point.isActiveAndEnabled || !drops.TryGetValue(point, out Vector3 position) ||
            !TownTreeHarvest.TryCollect(game.CurrentDay, position, InventoryProvider.Current, acornItem)) return;
        point.OnInteracted -= Collect;
        point.enabled = false;
        drops.Remove(point);
        Destroy(point.gameObject);
    }

    private bool FindLanding(Vector3 towardsPlayer, out Vector3 position)
    {
        // Drop on the player's side of the trunk, including when a boundary wall is behind it.
        Vector3 origin = player.transform.position - towardsPlayer * 0.3f + Vector3.up;
        float nearest = float.PositiveInfinity;
        position = default;
        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 12f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || hit.normal.y < 0.6f ||
                hit.transform.IsChildOf(player.transform) || hit.transform.IsChildOf(shakingTree)) continue;
            position = hit.point + Vector3.up * 0.015f;
            nearest = hit.distance;
        }
        return nearest < float.PositiveInfinity;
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
        Vector3 branch = renderer != null ? renderer.bounds.ClosestPoint(player.transform.position) : basePosition;
        branch.y = basePosition.y + Mathf.Max(0.45f, height * 0.8f);
        branch += towardsPlayer * 0.25f;
        leaves.EmitShake(branch);

        if (FindLanding(towardsPlayer, out landing) && TownTreeHarvest.TryDrop(game.CurrentDay, Random.Range(0, 5), landing))
        {
            fallingAcorn = CreateAcorn(branch);
            RefreshLabels(game.CurrentDay);
        }
        StartCoroutine(Animate(branch, towardsPlayer));
    }

    private IEnumerator Animate(Vector3 branch, Vector3 towardsPlayer)
    {
        const float shakeTime = 0.65f;
        Vector3 axis = Vector3.Cross(Vector3.up, towardsPlayer);
        if (axis.sqrMagnitude < 0.01f) axis = Vector3.forward;
        axis = transform.InverseTransformDirection(axis);
        for (float time = 0f; time < shakeTime; time += Time.deltaTime)
        {
            float shake = Mathf.Clamp01(time / shakeTime);
            float angle = 7f * Mathf.Sin(4f * Mathf.PI * shake) * (1f - shake);
            shakingTree.localRotation = Quaternion.AngleAxis(angle, axis) * restRotation;
            if (fallingAcorn != null)
            {
                fallingAcorn.position = Vector3.Lerp(branch, landing, shake * shake);
                fallingAcorn.Rotate(Vector3.forward, 180f * Time.deltaTime);
            }
            yield return null;
        }
        if (fallingAcorn != null)
        {
            MakeCollectible(fallingAcorn, landing);
            fallingAcorn = null;
            PlayAcornLand();
        }
        FinishShake();
    }

    private void PlayAcornLand()
    {
        if (acornLandSound == null) return;
        if (sfx == null)
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            var group = RaidAudio.SfxGroup;
            if (group != null)
            {
                // 설정의 효과음 볼륨을 따른다(마스터 볼륨은 믹서가 적용).
                sfx.outputAudioMixerGroup = group;
                sfx.ignoreListenerVolume = true;
            }
        }
        sfx.PlayOneShot(acornLandSound, acornLandVolume);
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
        TownUnlocks.Changed -= HandleUnlocked;
        if (game != null) game.OnDayChanged -= OnDayChanged;
        ClearModels();
        foreach (var tree in trees)
        {
            if (tree == null) continue;
            tree.OnInteracted -= Shake;
            tree.enabled = false;
        }
    }

}
