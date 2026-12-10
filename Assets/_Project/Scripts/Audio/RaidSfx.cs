using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Adds audio to existing raid events without changing their gameplay or AI noise.
internal sealed class RaidSfx : MonoBehaviour
{
    private static RaidSfx current;
    private readonly Dictionary<RaidDoor, bool> doors = new();
    private readonly List<RaidDoor> doorList = new();
    private readonly Dictionary<RaidDoor, AudioSource> doorSources = new();
    private PlayerController player;
    private PlayerInteractor interactor;
    private AudioClip doorOpen, furniture, climb, pickup, caught, thrown, warning;
    private float nextFurniture;
    private Vector3 lastPlayerPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CreateFor(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => CreateFor(scene);

    private static void CreateFor(Scene scene)
    {
        if (GameManager.IsRaidScene(scene.name)) EnsureInScene(scene);
    }

    internal static void EnsureInScene(Scene scene)
    {
        if (!scene.IsValid() || (current != null && current.gameObject.scene == scene)) return;
        var owner = new GameObject("Raid SFX");
        SceneManager.MoveGameObjectToScene(owner, scene);
        owner.AddComponent<RaidSfx>();
    }

    private void Awake()
    {
        current = this;
        doorOpen = Resources.Load<AudioClip>("RaidSfx/sfx_doorOpen");
        furniture = Resources.Load<AudioClip>("RaidSfx/sfx_dragFurniture1");
        climb = Resources.Load<AudioClip>("RaidSfx/sfx_woodHit");
        pickup = Resources.Load<AudioClip>("RaidSfx/sfx_impact_generic_light_01");
        caught = Resources.Load<AudioClip>("RaidSfx/sfx_maleCatch");
        thrown = Resources.Load<AudioClip>("RaidSfx/sfx_maleThrow");
        warning = Resources.Load<AudioClip>("RaidSfx/sfx_impact_bell_heavy_01");
        foreach (var door in FindObjectsByType<RaidDoor>(FindObjectsSortMode.None))
        {
            doorList.Add(door);
            doors[door] = door.IsOpening;
        }
    }

    private void OnEnable()
    {
        NoiseBus.OnNoise += OnNoise;
        NpcBrain.GrabMomentRaised += OnGrabMoment;
    }

    private void OnDisable()
    {
        NoiseBus.OnNoise -= OnNoise;
        NpcBrain.GrabMomentRaised -= OnGrabMoment;
        if (interactor != null) interactor.OnPickedUp -= OnPickedUp;
        if (current == this) current = null;
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                lastPlayerPosition = player.transform.position;
                interactor = player.GetComponent<PlayerInteractor>();
                if (interactor != null) interactor.OnPickedUp += OnPickedUp;
            }
        }

        if (player != null)
        {
            var position = player.transform.position;
            if (player.CurrentStateName == "Push" && (position - lastPlayerPosition).sqrMagnitude > 0.000001f &&
                Time.time >= nextFurniture)
            {
                Play(furniture, 0.45f);
                nextFurniture = Time.time + 1.2f;
            }
            lastPlayerPosition = position;
        }

        // A door's opening state changes once per successful open; the NPC already sounds its close.
        foreach (var door in doorList)
        {
            if (door == null) continue;
            bool opening = door.IsOpening;
            if (opening && !doors[door] && doorOpen != null)
            {
                if (!doorSources.TryGetValue(door, out var source) || source == null)
                    doorSources[door] = source = RaidAudio.Create3D(door.gameObject, 2f, 16f);
                source.PlayOneShot(doorOpen, 0.7f);
            }
            doors[door] = opening;
        }
    }

    private void OnNoise(NoiseEvent e)
    {
        if (e.Kind == "Climb") Play(climb, 0.3f);
    }

    private void OnPickedUp(ItemData item) => Play(pickup, 0.55f);
    private void OnGrabMoment(NpcBrain npc, NpcBrain.GrabMoment moment, Vector3 point)
    {
        if (npc == null || npc.gameObject.scene != gameObject.scene) return;
        var clip = moment switch
        {
            NpcBrain.GrabMoment.Caught => caught,
            NpcBrain.GrabMoment.Thrown => thrown,
            _ => null
        };
        if (clip != null && !npc.TryPlayResidentVoice(clip, 0.7f)) Play(clip, 0.7f);
    }
    internal static void PlayWarning() { if (current != null) Play(current.warning, 0.6f); }

    private static void Play(AudioClip clip, float volume)
    {
        if (clip != null && SoundManager.Instance != null) SoundManager.Instance.PlaySfx(clip, volume);
    }
}

internal sealed class FarmingSfx : MonoBehaviour
{
    private PlayerInteractor interactor;
    private AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CreateForScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => CreateForScene();

    private static void CreateForScene()
    {
        if (FindFirstObjectByType<FarmingSfx>() == null)
            new GameObject("Pickup SFX").AddComponent<FarmingSfx>();
    }

    private void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.clip = Resources.Load<AudioClip>("RaidSfx/sfx_farming");
        SettingsAudioGain.Bind(source, SettingsAudioChannel.Sfx);
    }

    private void Update()
    {
        if (interactor == null || !interactor.isActiveAndEnabled)
            interactor = FindFirstObjectByType<PlayerInteractor>();
        bool picking = interactor != null && interactor.isActiveAndEnabled && interactor.IsPicking;
        if (picking && source.clip != null && !source.isPlaying) source.Play();
        else if (!picking && source.isPlaying) source.Stop();
    }

    private void OnDisable()
    {
        if (source != null) source.Stop();
    }
}
