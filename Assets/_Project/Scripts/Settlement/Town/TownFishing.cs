using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(TownRiverWater))]
public sealed class TownFishing : MonoBehaviour
{
    private const float Reach = 4.5f;
    private enum Phase { Shore, Waiting, Bite, Reeling, Result }

    [SerializeField] private TownInteractor player;
    private readonly Dictionary<Vector2Int, List<Vector3>> pools = new();
    private TownInteractable station;
    private TownFishingHud hud;
    private Transform paw, modelTip;
    private GameObject rodPrefab, floatPrefab, rod, bobber, catchModel;
    private LineRenderer line;
    private Vector3 target, shore, castDirection;
    private float castTime;
    private Vector3 lastShoreCheck;
    private bool shoreChecked;
    private int displayedRemaining = -1;
    private Phase phase;
    private float remaining, tension, progress, fightTime, rhythm;
    private TownFishItem[] species;
    private TownFishItem fish;
    private int length;
    private bool locked;
    internal static Key CancelKey => KeyboardBindings.Control(KeyboardAction.Interact)?.keyCode == Key.Backspace
        ? Key.Delete : Key.Backspace;

    private static Vector2Int Bucket(Vector3 p) =>
        new(Mathf.FloorToInt(p.x / Reach), Mathf.FloorToInt(p.z / Reach));

    private void Start()
    {
        var river = GetComponent<TownRiverWater>();
        if (player == null || river.terrain == null) return;
        foreach (var v in GetComponent<MeshFilter>().sharedMesh.vertices)
        {
            var p = transform.TransformPoint(v);
            if (river.terrain.SampleHeight(p) + river.terrain.transform.position.y > p.y - .12f) continue;
            var cell = Bucket(p);
            if (!pools.TryGetValue(cell, out var points)) pools[cell] = points = new List<Vector3>();
            points.Add(p);
        }
        foreach (var bone in player.GetComponentsInChildren<Transform>(true))
            if (bone.name == "R_Mid1") { paw = bone; break; }
        rodPrefab = Resources.Load<GameObject>("HazelRod");
        floatPrefab = Resources.Load<GameObject>("RiverFloat");
        species = Resources.LoadAll<TownFishItem>("TownFish");
        if (paw == null || rodPrefab == null || floatPrefab == null || species.Length == 0 || pools.Count == 0)
        {
            Debug.LogError("마을 낚시의 강물, 앞발 또는 장비 에셋을 확인하세요.", this);
            return;
        }
        var point = new GameObject("Fishing shore");
        point.SetActive(false);
        point.transform.SetParent(transform, false);
        station = point.AddComponent<TownInteractable>();
        station.Configure("낚시하기", Reach, 3.2f);
        station.OnInteracted += Cast;
        hud = gameObject.AddComponent<TownFishingHud>();
    }

    private bool FindWater(out Vector3 water)
    {
        Vector3 origin = player.transform.position;
        var bucket = Bucket(origin);
        float best = Reach * Reach;
        bool found = false;
        water = default;
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
        {
            if (!pools.TryGetValue(bucket + new Vector2Int(x,z), out var points)) continue;
            foreach (var p in points)
            {
                var delta = p - origin;
                if (delta.y > .15f || delta.y < -3.2f) continue;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance >= best) continue;
                best = distance;
                water = p;
                found = true;
            }
        }
        return found;
    }

    private void Update()
    {
        if (station == null) return;
        if (phase == Phase.Shore)
        {
            int remainingCasts = FishingDay.Limit - FishingDay.UsedOn(GameManager.Instance.CurrentDay);
            if (displayedRemaining != remainingCasts)
            {
                displayedRemaining = remainingCasts;
                station.SetLabel(remainingCasts > 0 ? $"낚시하기 · 오늘 {remainingCasts}회 남음" : "오늘 낚시 종료 · 내일 다시 오세요");
            }
            var position = player.transform.position;
            if (shoreChecked && (position - lastShoreCheck).sqrMagnitude < .0025f) return;
            lastShoreCheck = position;
            shoreChecked = true;
            bool reachable = FindWater(out var water);
            if (reachable) station.transform.position = water;
            station.gameObject.SetActive(reachable);
            return;
        }
        if (Keyboard.current?[CancelKey].wasPressedThisFrame == true) { StopFishing(); return; }
        if (SettingsController.IsOpen) return;
        Tick(Time.deltaTime, KeyboardBindings.Pressed(KeyboardAction.Interact), KeyboardBindings.Held(KeyboardAction.Interact));
    }

    private void Cast(TownInteractable point)
    {
        if (phase != Phase.Shore || TownInputLock.IsLocked || !FindWater(out target)) return;
        if (!FishingDay.TryCast(GameManager.Instance.CurrentDay)) return;
        castDirection = Vector3.ProjectOnPlane(target - player.transform.position, Vector3.up).normalized;
        if (castDirection.sqrMagnitude < .01f) castDirection = player.transform.forward;
        shore = target;
        var terrain = GetComponent<TownRiverWater>().terrain;
        for (int i = 1; i <= 8; i++)
        {
            var next = shore + castDirection * (.35f * i);
            if (terrain.SampleHeight(next) + terrain.transform.position.y > shore.y - .12f) break;
            target = next;
        }
        castTime = Time.time;
        player.transform.rotation = Quaternion.LookRotation(castDirection);
        rod = Instantiate(rodPrefab);
        rod.transform.SetParent(paw, true);
        modelTip = rod.transform.Find("TipEye");
        bobber = Instantiate(floatPrefab, target, Quaternion.identity, transform);
        line = rod.AddComponent<LineRenderer>();
        line.sharedMaterial = floatPrefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        line.startWidth = .009f;
        line.endWidth = .005f;
        line.positionCount = 3;
        line.useWorldSpace = true;
        remaining = Random.Range(1.4f, 3.4f);
        fish = species[Random.Range(0, species.Length)];
        length = Random.Range(fish.lengthRangeCm.x, fish.lengthRangeCm.y + 1);
        rhythm = Random.value * Mathf.PI * 2;
        phase = Phase.Waiting;
        station.gameObject.SetActive(false);
        TownInputLock.Lock();
        locked = true;
        GameSaveSync.Current?.SaveTown();
        hud.Show("찌를 바라보세요", "찌가 잠기면 챔질하세요", false);
    }

    private void Tick(float dt, bool pressed, bool held)
    {
        remaining -= dt;
        string key = KeyboardBindings.Current.Label(KeyboardAction.Interact);
        switch (phase)
        {
            case Phase.Waiting:
                if (remaining > 0) break;
                phase = Phase.Bite;
                remaining = 1.25f;
                hud.Show("입질!", key + "를 눌러 챔질", false);
                break;
            case Phase.Bite:
                if (remaining <= 0) { Finish("물고기가 미끼를 놓쳤어요"); break; }
                if (!pressed) break;
                phase = Phase.Reeling;
                progress = .16f;
                tension = .32f;
                fightTime = 0;
                hud.Show("물고기를 끌어오세요", key + " 누르면 감기  ·  떼면 줄 풀기", true);
                hud.Meters(progress, tension);
                break;
            case Phase.Reeling:
                fightTime += dt;
                float pull = .5f + .5f * Mathf.Sin(fightTime * 2.2f + rhythm);
                tension = Mathf.Clamp01(tension + dt * (held ? .18f + .39f * pull : -.61f));
                progress = Mathf.Clamp01(progress + dt * (held ? .20f - .06f * pull : -.065f));
                hud.Meters(progress, tension);
                if (tension >= 1) Finish("장력이 너무 높아 줄이 끊어졌어요");
                else if (progress <= 0) Finish("물고기가 줄을 풀고 달아났어요");
                else if (progress >= 1)
                {
                    catchModel = Instantiate(fish.model, bobber.transform);
                    catchModel.transform.localScale = Vector3.one * (length / 30f);
                    catchModel.transform.localPosition = Vector3.down * .12f;
                    catchModel.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                    bool stored = InventoryProvider.Current?.TryAdd(fish) == true;
                    Finish(stored ? $"{fish.displayName} {length} cm · 가방에 담았어요!"
                        : $"{fish.displayName} 방생 · 가방에 자리가 없어요");
                }
                break;
            case Phase.Result:
                if (remaining <= 0) StopFishing();
                break;
        }
    }

    private void LateUpdate()
    {
        if (!locked) return;
        float bob = Mathf.Sin(Time.time * (phase == Phase.Bite ? 13f : 3.5f));
        var position = target + Vector3.up * (phase == Phase.Bite ? -.065f + bob * .04f : bob * .016f);
        if (phase == Phase.Reeling)
            position = Vector3.Lerp(position, shore, progress) +
                Vector3.Cross(Vector3.up, castDirection) * (.12f * Mathf.Sin(fightTime * 3));
        var direction = castDirection + Vector3.up * (.60f + (phase == Phase.Reeling ? tension * .65f : 0));
        rod.transform.SetPositionAndRotation(paw.position, Quaternion.FromToRotation(Vector3.up, direction.normalized));
        var tip = modelTip.position;
        float cast = Mathf.Clamp01((Time.time - castTime) / .48f);
        if (cast < 1)
            position = Vector3.Lerp(tip, position, cast) + Vector3.up * Mathf.Sin(cast * Mathf.PI) * .42f;
        if (catchModel != null)
            position = Vector3.Lerp(shore, tip - Vector3.up * .34f, Mathf.Clamp01((2.5f - remaining) * 2));
        bobber.transform.position = position;
        line.SetPosition(0, tip);
        line.SetPosition(1, Vector3.Lerp(tip, position, .5f) - Vector3.up * .12f);
        line.SetPosition(2, position);
    }

    private void Finish(string message)
    {
        phase = Phase.Result;
        remaining = 2.5f;
        hud.Show(message, "", false);
    }

    private void StopFishing()
    {
        phase = Phase.Shore;
        shoreChecked = false;
        if (rod != null) Destroy(rod);
        if (bobber != null) Destroy(bobber);
        catchModel = null;
        if (hud != null) hud.Hide();
        if (locked) TownInputLock.Unlock();
        locked = false;
    }

    private void OnDisable()
    {
        StopFishing();
        if (station != null) station.gameObject.SetActive(false);
    }
}

internal static class FishingDay
{
    internal const int Limit = 3;
    private static int day, casts;

    internal static int UsedOn(int gameDay) => gameDay == day ? casts : 0;

    internal static bool TryCast(int gameDay)
    {
        int used = UsedOn(gameDay);
        if (used >= Limit) return false;
        Restore(gameDay, used + 1);
        return true;
    }

    internal static void Restore(int gameDay, int used)
    {
        day = gameDay;
        casts = used;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Restore(0, 0);
}
