using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 밤사이 창고 도난 이벤트. NestSleepController가 암전 중(화면이 검을 때) TryBegin()으로 굴리고, 발생하면 Play()를 기다린다.
// 확률은 창고 확장(storage_expand) 레벨로 정한다: 0단계 30%, 1단계 15%, 2단계 0%.
// 3일차 아침부터 일어날 수 있다(firstTheftDay. 2일차 밤에 잠들 때가 처음).
// 발생하면 창고에서 서로 다른 물품 2가지를 무작위로 골라 각각 한 뭉치(칸)를 통째로 없앤다.
// 연출: 암전을 extraDarkSeconds만큼 늘리고 그동안 부스럭 소리(sfx_farming)를 낸다. 기상하면 창고 뚜껑이 조금 열려 있다(StorageDoorAjar).
// 도난 뒤 처음 창고와 상호작용하면 창고 화면을 열기 전에 다람쥐가 없어진 물품을 말하고(PlayDiscovery), 뚜껑이 닫힌다.
// 이 순서는 StorageController가 HasPendingDiscovery를 보고 정한다.
// 창고가 비어 있으면 훔칠 것이 없으므로 이벤트 자체가 일어나지 않는다(소리도 없음).
public class NightStorageTheft : MonoBehaviour
{
    public readonly struct StolenItem
    {
        public readonly ItemData item;
        public readonly int count;

        public StolenItem(ItemData item, int count)
        {
            this.item = item;
            this.count = count;
        }
    }

    [Header("확률")]
    [Tooltip("창고 확장 레벨별 발생 확률(0~1). 인덱스가 레벨이다. 레벨이 배열보다 크면 마지막 값을 쓴다.")]
    [SerializeField] private float[] chanceByStorageLevel = { 0.3f, 0.15f, 0f };
    [Tooltip("이 날짜의 아침부터 일어날 수 있다(잠든 뒤 바뀐 날짜 기준). 3이면 2일차 밤에 잠들 때부터.")]
    [SerializeField, Min(1)] private int firstTheftDay = 3;

    [Header("도난")]
    [Tooltip("없앨 물품 종류 수. 종류마다 한 뭉치(칸)를 통째로 없앤다.")]
    [SerializeField, Min(1)] private int itemKindsToSteal = 2;

    [Header("연출")]
    [Tooltip("이벤트가 일어나면 암전을 이만큼 더 늘린다(초). 그동안 부스럭 소리를 낸다.")]
    [SerializeField, Min(0f)] private float extraDarkSeconds = 1.5f;
    [Tooltip("비워 두면 코드로 만든 부스럭 소리를 쓴다. 넣으면 extraDarkSeconds 동안 재생한다(짧으면 반복, 길면 끝을 줄여 끊는다).")]
    [SerializeField] private AudioClip rustleClip;
    [SerializeField, Range(0f, 1f)] private float rustleVolume = 0.9f;
    [Tooltip("기상 후 조금 열려 있을 창고 문.")]
    [SerializeField] private StorageDoorAjar storageDoor;

    [Header("발견 대사(도난 뒤 처음 창고와 상호작용할 때)")]
    [Tooltip("대화창을 띄울 화면 캔버스(1920x1080 기준 ScreenSpaceOverlay).")]
    [SerializeField] private Canvas dialogueCanvas;
    [SerializeField] private string speaker = "다람쥐";
    [Tooltip("{items}는 없어진 물품 이름, {이/가}는 그 뒤에 붙는 조사로 바뀐다.")]
    [SerializeField, TextArea] private string discoveryLine = "{items}{이/가} 없어졌어! 누가 훔쳐 간 거야..";

    // 디버그: 다음 취침에서 확률과 상관없이 일어나게 한다(한 번 쓰면 꺼진다).
    public static bool ForceNextNight;

    private AudioClip generatedRustle;
    private readonly List<StolenItem> lastStolen = new List<StolenItem>();
    private bool pendingDiscovery;
    private TownDialogueBox discoveryBox;
    private bool holdsLock;

    // 도난을 아직 창고에서 확인하지 않았다(다음 창고 상호작용 때 발견 대사를 보여 준다).
    public bool HasPendingDiscovery => pendingDiscovery && lastStolen.Count > 0;

    // 마지막 Play()에서 없앤 물품(기상 대사에 쓴다).
    public IReadOnlyList<StolenItem> LastStolen => lastStolen;

    // 물품 이름 목록. 예: "도토리, 나뭇가지"
    public static string NameList(IReadOnlyList<StolenItem> stolen)
    {
        var names = new List<string>();
        foreach (StolenItem s in stolen)
        {
            if (s.item != null)
            {
                names.Add(!string.IsNullOrEmpty(s.item.displayName) ? s.item.displayName : s.item.name);
            }
        }

        return string.Join(", ", names);
    }

    // 이벤트가 끝난 뒤(물건을 없애고 문을 연 뒤) 한 번 발생한다.
    public event Action<IReadOnlyList<StolenItem>> OnStolen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ForceNextNight = false;
    }

    // 현재 창고 확장 레벨의 발생 확률(0~1).
    public float CurrentChance
    {
        get
        {
            if (chanceByStorageLevel == null || chanceByStorageLevel.Length == 0)
            {
                return 0f;
            }

            int level = NestStateProvider.Current.GetLevel(NestUpgradeIds.StorageExpand);
            int index = Mathf.Clamp(level, 0, chanceByStorageLevel.Length - 1);
            return Mathf.Clamp01(chanceByStorageLevel[index]);
        }
    }

    // 잠이 실제로 하루를 넘겼고(GameManager가 아침으로 바꿈) 창고에 물건이 있으면 확률을 굴린다.
    public bool TryBegin()
    {
        GameManager manager = GameManager.Instance;
        if (manager != null)
        {
            if (manager.CurrentPhase != DayPhase.MorningNest)
            {
                return false;
            }

            // RequestSleep 뒤라 CurrentDay는 이미 하루 늘었다(일어난 아침의 날짜).
            if (manager.CurrentDay < firstTheftDay && !ForceNextNight)
            {
                return false;
            }
        }

        IStorageContainer storage = NestStorageProvider.Current;
        if (storage == null || storage.Items.Count == 0)
        {
            return false;
        }

        bool happen = ForceNextNight || UnityEngine.Random.value < CurrentChance;
        ForceNextNight = false;
        return happen;
    }

    public IEnumerator Play()
    {
        List<StolenItem> stolen = StealItems();
        lastStolen.Clear();
        lastStolen.AddRange(stolen);
        pendingDiscovery = stolen.Count > 0;
        Debug.Log($"[NightTheft] 창고 도난: {Describe(stolen)}", this);

        AudioSource source = CreateSource();
        source.clip = rustleClip != null ? rustleClip : GetGeneratedRustle();
        source.loop = rustleClip != null;
        source.volume = rustleVolume;
        source.Play();

        float elapsed = 0f;
        const float fadeTail = 0.35f;
        while (elapsed < extraDarkSeconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float remaining = extraDarkSeconds - elapsed;
            if (remaining < fadeTail)
            {
                source.volume = rustleVolume * Mathf.Clamp01(remaining / fadeTail);
            }
        }

        source.Stop();
        Destroy(source);

        if (storageDoor != null)
        {
            storageDoor.SetAjar(true);
        }

        OnStolen?.Invoke(stolen);
    }

    [ContextMenu("Force Theft Next Night (Debug)")]
    private void ForceNextNightFromInspector()
    {
        ForceNextNight = true;
        Debug.Log("[NightTheft] 다음 취침에 도난이 반드시 일어납니다.", this);
    }

    // 발견 대사를 보여 주고 뚜껑을 닫는다. 대사 동안 TownInputLock을 건다. 끝나면 onFinished(창고 열기)를 부른다.
    public IEnumerator PlayDiscovery(Action onFinished)
    {
        pendingDiscovery = false;
        AcquireLock();
        if (!string.IsNullOrWhiteSpace(discoveryLine) && dialogueCanvas != null)
        {
            if (discoveryBox == null)
            {
                discoveryBox = TownDialogueBox.Create(dialogueCanvas.rootCanvas.transform);
                discoveryBox.SkipVisible = false;
            }

            string items = NameList(lastStolen);
            string text = discoveryLine.Replace("{items}", items).Replace("{이/가}", SubjectParticle(items));
            yield return discoveryBox.Think(speaker, text);
            discoveryBox.HideAll();
        }

        if (storageDoor != null)
        {
            storageDoor.SetAjar(false);
        }

        ReleaseLock();
        onFinished?.Invoke();
    }

    // 마지막 글자에 받침이 있으면 "이", 없으면 "가". 한글이 아니면 "이(가)".
    public static string SubjectParticle(string word)
    {
        if (string.IsNullOrEmpty(word))
        {
            return "이";
        }

        char last = word[word.Length - 1];
        if (last < 0xAC00 || last > 0xD7A3)
        {
            return "이(가)";
        }

        return (last - 0xAC00) % 28 != 0 ? "이" : "가";
    }

    private void OnDisable()
    {
        if (discoveryBox != null)
        {
            discoveryBox.HideAll();
        }

        ReleaseLock();
    }

    private void AcquireLock()
    {
        if (!holdsLock)
        {
            holdsLock = true;
            TownInputLock.Lock();
        }
    }

    private void ReleaseLock()
    {
        if (holdsLock)
        {
            holdsLock = false;
            TownInputLock.Unlock();
        }
    }

    private void OnDestroy()
    {
        if (generatedRustle != null)
        {
            Destroy(generatedRustle);
        }
    }

    private List<StolenItem> StealItems()
    {
        var stolen = new List<StolenItem>();
        IStorageContainer storage = NestStorageProvider.Current;
        if (storage == null)
        {
            return stolen;
        }

        var kinds = new List<ItemData>();
        foreach (StoredItem stored in storage.Items)
        {
            if (stored.item != null && !kinds.Contains(stored.item))
            {
                kinds.Add(stored.item);
            }
        }

        int steal = Mathf.Min(itemKindsToSteal, kinds.Count);
        for (int k = 0; k < steal; k++)
        {
            int pick = UnityEngine.Random.Range(k, kinds.Count);
            (kinds[k], kinds[pick]) = (kinds[pick], kinds[k]);
            ItemData kind = kinds[k];

            // 같은 물품이 여러 뭉치면 그중 하나를 고른다.
            var stacks = new List<StoredItem>();
            foreach (StoredItem stored in storage.Items)
            {
                if (stored.item == kind)
                {
                    stacks.Add(stored);
                }
            }

            StoredItem target = stacks[UnityEngine.Random.Range(0, stacks.Count)];
            int taken = storage.RemoveAt(target.origin, target.count);
            if (taken > 0)
            {
                stolen.Add(new StolenItem(kind, taken));
            }
        }

        return stolen;
    }

    private static string Describe(List<StolenItem> stolen)
    {
        var parts = new List<string>();
        foreach (StolenItem s in stolen)
        {
            string name = !string.IsNullOrEmpty(s.item.displayName) ? s.item.displayName : s.item.name;
            parts.Add($"{name} x{s.count}");
        }

        return parts.Count > 0 ? string.Join(", ", parts) : "(없음)";
    }

    private AudioSource CreateSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        var group = RaidAudio.SfxGroup;
        if (group != null)
        {
            // 설정의 효과음 볼륨을 따른다(마스터 볼륨은 믹서가 적용).
            source.outputAudioMixerGroup = group;
            source.ignoreListenerVolume = true;
        }

        return source;
    }

    private AudioClip GetGeneratedRustle()
    {
        if (generatedRustle == null || generatedRustle.length + 0.01f < extraDarkSeconds)
        {
            if (generatedRustle != null)
            {
                Destroy(generatedRustle);
            }

            generatedRustle = CreateRustle(Mathf.Max(0.5f, extraDarkSeconds), UnityEngine.Random.Range(1, int.MaxValue));
        }

        return generatedRustle;
    }

    // 부스럭 소리: 짧은 덩어리 여러 개. 각 덩어리는 고역 노이즈에 잘게 튀는 알갱이(바스락)를 얹고 부드럽게 오르내린다.
    private static AudioClip CreateRustle(float seconds, int seed)
    {
        const int rate = 44100;
        int length = Mathf.Max(1, Mathf.CeilToInt(seconds * rate));
        var data = new float[length];
        var random = new System.Random(seed);
        float Next() => (float)random.NextDouble();

        float time = 0.1f + Next() * 0.2f;
        while (time < seconds - 0.25f)
        {
            float burst = 0.15f + Next() * 0.5f;
            float amplitude = 0.4f + Next() * 0.6f;
            int start = (int)(time * rate);
            int count = Mathf.Min(length - start, (int)(burst * rate));
            float smooth = 0f;
            float previous = 0f;
            float grain = 0f;
            for (int i = 0; i < count; i++)
            {
                float x = i / (float)count;
                float envelope = Mathf.Sin(Mathf.PI * x);
                if (Next() < 0.0025f)
                {
                    grain = 0.5f + Next() * 0.8f; // 바스락하고 튀는 순간
                }

                grain *= 0.9965f;
                smooth += ((Next() * 2f - 1f) - smooth) * 0.45f;
                float high = smooth - previous; // 낮은 웅웅거림을 걷어 낸다
                previous = smooth;
                data[start + i] += high * amplitude * envelope * (0.2f + grain);
            }

            time += burst + 0.05f + Next() * 0.45f;
        }

        float peak = 0f;
        for (int i = 0; i < length; i++)
        {
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }

        if (peak > 0f)
        {
            float gain = 0.8f / peak;
            for (int i = 0; i < length; i++)
            {
                data[i] *= gain;
            }
        }

        AudioClip clip = AudioClip.Create("NightRustle", length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
