using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(TownRiverWater))]
public sealed class TownFishing : MonoBehaviour
{
    internal const float GoodTensionMin = .28f, GoodTensionMax = .78f;
    private const float Reach = 4.5f;
    private enum Phase { Shore, Waiting, Bite, Reeling, Result }

    [SerializeField] private TownInteractor player;
    private readonly Dictionary<Vector2Int, List<Vector3>> pools = new();
    private TownInteractable station;
    private TownFishingHud hud;
    private TownFishingEffects effects;
    private TownFishingCast castGeometry;
    private TownRiverWater river;
    private Transform paw, modelTip;
    private GameObject rodPrefab, floatPrefab, rod, bobber, catchModel;
    private LineRenderer line;
    private Vector3 target, shore, castDirection;
    private float rodLift;
    private bool overDeck;
    private float castTime;
    private Vector3 lastShoreCheck;
    private bool shoreChecked;
    private int displayedRemaining = -1;
    private Phase phase;
    private float remaining, tension, progress, fightTime, slackTime, strength, burstOffset;
    private float goodTensionMin, goodTensionMax;
    private int burstSide, castFrame;
    private bool rushing;
    private float bonusUntil;
    private TownRiverSchool school;
    private TownRiverSchool.Swimmer swimmer;
    private TownFishItem[] species;
    private TownFishItem nightFish;
    private Material paintedSky;
    internal const float NightFishChance = .30f;
    private TownFishItem fish;
    private int length;
    private bool locked;
    private GameManager dayManager;
    internal static Key CancelKey => KeyboardBindings.Control(KeyboardAction.Interact)?.keyCode == Key.Backspace
        ? Key.Delete : Key.Backspace;

    // Surface highlights yield to the float until the catch leaves the water.
    internal bool TryGetFloatPosition(out Vector3 position)
    {
        if (bobber && phase is Phase.Waiting or Phase.Bite or Phase.Reeling)
        {
            position = bobber.transform.position;
            return true;
        }
        position = default;
        return false;
    }

    internal bool TryGetDeckCast(out Vector3 near, out Vector3 far, out TownFishingCast geometry)
    {
        near = shore;
        far = target;
        geometry = castGeometry;
        return locked && overDeck && bobber && (phase != Phase.Result || remaining > 1.68f);
    }

    private static Vector2Int Bucket(Vector3 p) =>
        new(Mathf.FloorToInt(p.x / Reach), Mathf.FloorToInt(p.z / Reach));

    private void Start()
    {
        river = GetComponent<TownRiverWater>();
        if (player == null || river.terrain == null) return;
        foreach (var v in GetComponent<MeshFilter>().sharedMesh.vertices)
        {
            var p = transform.TransformPoint(v);
            if (!river.HasDepth(p, .12f)) continue;
            var cell = Bucket(p);
            if (!pools.TryGetValue(cell, out var points)) pools[cell] = points = new List<Vector3>();
            points.Add(p);
        }
        foreach (var bone in player.GetComponentsInChildren<Transform>(true))
            if (bone.name == "R_Mid1") { paw = bone; break; }
        rodPrefab = Resources.Load<GameObject>("HazelRod");
        floatPrefab = Resources.Load<GameObject>("RiverFloat");
        species = Resources.LoadAll<TownFishItem>("TownFish");
        nightFish = Resources.Load<TownFishItem>("TownRareFish/Lanternfish");
        paintedSky = Resources.Load<Material>("NestStarryNightSky");
        if (paw == null || rodPrefab == null || floatPrefab == null || species.Length == 0 || pools.Count == 0)
        {
            Debug.LogError("마을 낚시의 강물, 앞발 또는 장비 에셋을 확인하세요.", this);
            return;
        }
        school = new TownRiverSchool(river, species, pools.Values, player.transform.position);
        castGeometry = new TownFishingCast(player.transform, paw, rodPrefab);
        var point = new GameObject("Fishing shore");
        point.SetActive(false);
        point.transform.SetParent(transform, false);
        station = point.AddComponent<TownInteractable>();
        station.Configure("낚시하기", Reach, 3.2f);
        station.OnInteracted += Cast;
        hud = gameObject.AddComponent<TownFishingHud>();
        effects = gameObject.AddComponent<TownFishingEffects>();
        effects.Initialize();
        dayManager = GameManager.Instance;
        if (dayManager != null)
        {
            dayManager.OnDayChanged += OnDayChanged;
            RefreshQuota(dayManager.CurrentDay);
        }
    }

    private void OnDayChanged(int day)
    {
        FishingDay.BeginDay(day);
        shoreChecked = false;
        RefreshQuota(day);
    }

    private void RefreshQuota(int day)
    {
        int remainingCasts = FishingDay.Limit - FishingDay.UsedOn(day);
        if (displayedRemaining == remainingCasts) return;
        displayedRemaining = remainingCasts;
        station.SetLabel(remainingCasts > 0 ? $"낚시하기 · 오늘 {remainingCasts}회 남음" : "오늘 낚시 종료 · 자고 일어나면 3회 충전");
    }

    private bool FindWater(out Vector3 water, out float lift)
    {
        castGeometry.RefreshSupport(river.terrain.transform);
        Vector3 origin = player.transform.position;
        var bucket = Bucket(origin);
        float best = Reach * Reach;
        bool found = false;
        water = default;
        lift = .60f;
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
                var direction = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
                if (direction.sqrMagnitude < .01f) direction = player.transform.forward;
                if (!castGeometry.TryAngle(p, direction, out float candidateLift)) continue;
                best = distance;
                water = p;
                lift = candidateLift;
                found = true;
            }
        }
        return found;
    }

    private void Update()
    {
        if (station == null) return;
        if (!SettingsController.IsOpen) school.Patrol(Time.deltaTime);
        if (phase == Phase.Shore)
        {
            // 첫날 튜토리얼 동안, 그리고 햄스터와 이야기해 해금하기 전에는 낚시 지점을 띄우지 않는다.
            if (TownTutorialDay1.InProgress || !TownUnlocks.FishingAndTrees)
            {
                if (station.gameObject.activeSelf) station.gameObject.SetActive(false);
                shoreChecked = false;
                return;
            }

            RefreshQuota(GameManager.Instance.CurrentDay);
            var position = player.transform.position;
            if (shoreChecked && (position - lastShoreCheck).sqrMagnitude < .0025f) return;
            lastShoreCheck = position;
            shoreChecked = true;
            bool reachable = FindWater(out var water, out _);
            if (reachable)
            {
                station.transform.position = water;
                school.GatherAtBank(water);
            }
            station.gameObject.SetActive(reachable);
            return;
        }
        if (Keyboard.current?[CancelKey].wasPressedThisFrame == true) { StopFishing(); return; }
        if (SettingsController.IsOpen) return;
        Tick(Time.deltaTime, KeyboardBindings.Pressed(KeyboardAction.Interact), KeyboardBindings.Held(KeyboardAction.Interact));
    }

    private void Cast(TownInteractable point)
    {
        if (phase != Phase.Shore || TownInputLock.IsLocked || !FindWater(out target, out rodLift)) return;
        if (!FishingDay.TryCast(GameManager.Instance.CurrentDay)) return;
        castDirection = Vector3.ProjectOnPlane(target - player.transform.position, Vector3.up).normalized;
        if (castDirection.sqrMagnitude < .01f) castDirection = player.transform.forward;
        shore = target;
        Vector3 below = new Vector3(player.transform.position.x, river.waterLevel, player.transform.position.z);
        overDeck = castGeometry.OnStructure ||
            (river.HasDepth(below, .12f) && !castGeometry.OpenSurface(below));
        float sag = overDeck ? .02f : .12f;
        Vector3 tip = castGeometry.Tip(castGeometry.PredictedGrip(castDirection), castDirection, rodLift);
        target = school.Reachable(shore, shore + castDirection * 2.8f);
        target = castGeometry.ExposedRoute(shore, target, tip, sag);
        var special = NightFishAvailable() && Random.value < NightFishChance ? nightFish : null;
        swimmer = school.Approach(target, special);
        castFrame = Time.frameCount;
        castTime = Time.time;
        player.transform.rotation = Quaternion.LookRotation(castDirection);
        rod = Instantiate(rodPrefab);
        rod.transform.SetParent(paw, true);
        modelTip = rod.transform.Find("TipEye");
        bobber = Instantiate(floatPrefab, target, Quaternion.identity, transform);
        line = rod.AddComponent<LineRenderer>();
        line.sharedMaterial = floatPrefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        effects.StyleLine(line);
        line.startWidth = .009f;
        line.endWidth = .005f;
        line.positionCount = 3;
        line.useWorldSpace = true;
        remaining = Random.Range(1.4f, 3.4f);
        fish = swimmer.Fish;
        length = swimmer.Length;
        // Make the five common species meaningfully different, reserving the
        // hardest end of the scale for high-value rare fish.
        strength = .60f * Mathf.InverseLerp(5f, 15f, fish.baseValue) +
            .40f * Mathf.InverseLerp(15f, 50f, fish.baseValue);
        goodTensionMin = Mathf.Lerp(GoodTensionMin, .42f, strength);
        goodTensionMax = Mathf.Lerp(GoodTensionMax, .66f, strength);
        phase = Phase.Waiting;
        station.gameObject.SetActive(false);
        TownInputLock.Lock(allowCameraRotation: true);
        locked = true;
        GameSaveSync.Current?.SaveTown();
        hud.Show("입질 기다리는 중", "찌가 잠기면 챔질할 때예요", false);
        hud.SetTensionBand(goodTensionMin, goodTensionMax);
    }

    private bool NightFishAvailable()
    {
        return nightFish != null && paintedSky != null &&
            GameManager.Instance.CurrentPhase == DayPhase.EveningSort &&
            NestInteriorPlacement.HasStarryPainting && RenderSettings.skybox == paintedSky;
    }

    private void Tick(float dt, bool pressed, bool held)
    {
        effects.Advance(dt);
        remaining -= dt;
        string key = KeyboardBindings.Current.Label(KeyboardAction.Interact);
        switch (phase)
        {
            case Phase.Waiting:
                swimmer.Swim(target, 1.35f, dt);
                if (Time.time - castTime >= .48f) effects.FloatWake(target, dt);
                if (pressed && castFrame != Time.frameCount) { Finish("너무 일찍 채서 물고기가 놀랐어요"); break; }
                if (remaining > 0 || Vector3.Distance(swimmer.Body.position, target + Vector3.down * TownRiverSchool.Depth) > .085f) break;
                phase = Phase.Bite;
                remaining = Mathf.Lerp(1.25f, .65f, strength);
                hud.Show("입질", key + "  지금 눌러 챔질", false);
                break;
            case Phase.Bite:
                if (remaining <= 0) { Finish("물고기가 미끼를 놓쳤어요"); break; }
                if (!pressed) break;
                phase = Phase.Reeling;
                progress = .16f;
                tension = goodTensionMin;
                fightTime = 0;
                slackTime = burstOffset = 0;
                StartRecovery(false);
                hud.Meters(progress, tension);
                break;
            case Phase.Reeling:
                TickFight(dt, pressed, held);
                if (tension >= 1) Finish("장력이 너무 높아 줄이 끊어졌어요");
                else if (progress <= 0 || slackTime > Mathf.Lerp(1.25f, .75f, strength)) Finish("줄이 느슨해져 물고기가 달아났어요");
                else if (progress >= 1)
                {
                    bool stored = InventoryProvider.Current?.TryAdd(fish) == true;
                    if (stored)
                    {
                        catchModel = swimmer.Body.gameObject;
                        school.Release(true);
                        swimmer = null;
                        catchModel.transform.SetParent(bobber.transform, false);
                        catchModel.transform.localPosition = Vector3.down * .12f;
                        catchModel.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                    }
                    Finish(stored ? $"{fish.displayName} {length} cm"
                        : $"{fish.displayName} 방생 · 가방에 자리가 없어요");
                }
                break;
            case Phase.Result:
                hud.AdvanceResult(dt);
                if (remaining <= 0) StopFishing();
                break;
        }
    }

    private void StartRecovery(bool bonus)
    {
        rushing = false;
        bonusUntil = bonus ? fightTime + Mathf.Lerp(.85f, .55f, strength) : -1f;
        remaining = Random.Range(1.9f, 2.7f) * Mathf.Lerp(1.1f, .82f, strength);
        string key = KeyboardBindings.Current.Label(KeyboardAction.Interact);
        hud.Show(bonus ? "물고기가 지쳤어요" : "릴 감기",
            key + "  길게 눌러 감기 · 초록 구간에서 유지", true);
    }

    private void TickFight(float dt, bool pressed, bool held)
    {
        fightTime += dt;
        if (remaining <= 0)
        {
            if (rushing) StartRecovery(true);
            else
            {
                rushing = true;
                burstSide = Random.value < .5f ? -1 : 1;
                remaining = Random.Range(1f, 1.6f) + strength * .5f;
                string key = KeyboardBindings.Current.Label(KeyboardAction.Interact);
                hud.Show(burstSide > 0 ? "오른쪽으로 달아나요" : "왼쪽으로 달아나요",
                    key + "  장력이 높으면 떼고, 낮으면 눌러 감기", true);
                effects.BeginRush(swimmer.Body.position + Vector3.up * TownRiverSchool.Depth);
            }
        }
        // During a run, the line tightens quickly but releasing the reel always lowers tension.
        float drag = rushing ? Mathf.Lerp(.17f, .42f, strength) : 0f;
        tension = Mathf.Clamp01(tension + dt * (drag + (held ? .31f : -.63f)));
        bool inBand = tension >= goodTensionMin && tension <= goodTensionMax;
        slackTime = tension < .12f ? slackTime + dt : 0f;
        float previousProgress = progress;
        if (pressed && fightTime <= bonusUntil && inBand)
        {
            progress += Mathf.Lerp(.09f, .055f, strength);
            bonusUntil = -1f;
        }
        float gain = held && inBand ? Mathf.Lerp(.29f, .17f, strength) : -Mathf.Lerp(.018f, .04f, strength);
        if (rushing) gain = gain * Mathf.Lerp(.60f, .35f, strength) - (inBand ? 0f : Mathf.Lerp(.025f, .075f, strength));
        progress = Mathf.Clamp01(progress + gain * dt);
        hud.Meters(progress, tension);

        burstOffset = Mathf.MoveTowards(burstOffset, rushing ? burstSide * 1.25f : 0f, dt * 1.6f);
        Vector3 center = Vector3.Lerp(target, shore, progress);
        Vector3 across = Vector3.Cross(Vector3.up, castDirection);
        Vector3 goal = school.Reachable(center, center + across * (burstOffset + .15f * Mathf.Sin(fightTime * 3f)));
        Vector3 from = swimmer.Body.position + Vector3.up * TownRiverSchool.Depth;
        goal = school.Reachable(from, goal);
        if (overDeck)
        {
            Vector3 tip = castGeometry.Tip(paw.position, castDirection, rodLift);
            goal = castGeometry.ExposedRoute(from, goal, tip, .02f);
        }
        swimmer.Swim(goal, rushing ? 2.1f : 1.1f, dt);
        effects.Fight(dt, swimmer.Body.position + Vector3.up * TownRiverSchool.Depth, rushing, progress > previousProgress);
    }

    private void LateUpdate()
    {
        if (!locked) return;
        float bob = Mathf.Sin(Time.time * (phase == Phase.Bite ? 13f : 3.5f));
        var position = target + Vector3.up * (phase == Phase.Bite ? -.065f + bob * .04f : bob * .016f);
        if (phase == Phase.Waiting && remaining < 1f)
            position.y -= .035f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 11f)), 4);
        if (phase == Phase.Reeling)
            position = swimmer.Body.position + Vector3.up * TownRiverSchool.Depth;
        float lift = rodLift + (!overDeck && phase == Phase.Reeling ? tension * .65f : 0f);
        if (overDeck && catchModel == null)
            castGeometry.TryAdjustedAngle(paw.position, castDirection, position, lift, out lift);
        rod.transform.SetPositionAndRotation(paw.position, TownFishingCast.Rotation(castDirection, lift));
        var tip = modelTip.position;
        float cast = Mathf.Clamp01((Time.time - castTime) / .48f);
        if (cast < 1)
            position = Vector3.Lerp(tip, position, cast) + Vector3.up * Mathf.Sin(cast * Mathf.PI) * .42f;
        if (catchModel != null)
        {
            float landed = Mathf.Clamp01((2.5f - remaining) * 2);
            position = Vector3.Lerp(shore, tip - Vector3.up * (overDeck ? .12f : .34f), landed);
            if (overDeck) position += Vector3.up * Mathf.Sin(landed * Mathf.PI) * .4f;
        }
        bobber.transform.position = position;
        line.SetPosition(0, tip);
        line.SetPosition(1, Vector3.Lerp(tip, position, .5f) - Vector3.up * (overDeck ? .02f : .12f));
        line.SetPosition(2, position);
    }

    private void Finish(string message)
    {
        bool landed = catchModel != null;
        bool fought = phase == Phase.Reeling;
        Vector3 surface = swimmer != null ? swimmer.Body.position + Vector3.up * TownRiverSchool.Depth : shore;
        effects.Result(surface, landed);
        school.Release(false);
        swimmer = null;
        phase = Phase.Result;
        remaining = 2.5f;
        hud.Show(message, "", fought);
        if (fought) hud.Result(landed, landed ? fish.icon : null);
    }

    private void StopFishing()
    {
        phase = Phase.Shore;
        school?.Release(false);
        swimmer = null;
        shoreChecked = false;
        if (rod != null) Destroy(rod);
        if (bobber != null) Destroy(bobber);
        catchModel = null;
        effects?.Clear();
        if (hud != null) hud.Hide();
        if (locked) TownInputLock.Unlock(allowCameraRotation: true);
        locked = false;
    }

    private void OnDisable()
    {
        StopFishing();
        if (station != null) station.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (dayManager != null) dayManager.OnDayChanged -= OnDayChanged;
        school?.Dispose();
    }
}

internal static class FishingDay
{
    internal const int Limit = 3;
    private static int day, casts;

    internal static int UsedOn(int gameDay) => gameDay == day ? casts : 0;

    internal static void BeginDay(int gameDay)
    {
        if (day != gameDay) Restore(gameDay, 0);
    }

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
