using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-40)]
public sealed class InteriorMusicPlayer : MonoBehaviour
{
    private const float Radius = 15f;
    private const float RecordDegreesPerSecond = 200f; // 33⅓ RPM
    private static readonly List<InteriorMusicPlayer> Players = new();
    private static readonly List<(AudioSource Source, bool WasMuted)> SceneBgmVoices = new();
    private static SoundManager mutedManager;
    private static InteriorMusicPlayer openMenu;
    private WorldItem item;
    private PlayerInteractor actor;
    private InventoryToggle inventoryToggle;
    private AudioSource source;
    private Transform recordRotor;
    private Collider pickupCollider;
    private AudioClip[] tracks;
    private bool turntable;
    private Vector2 scroll;
    private int selected = -1;
    private GUIStyle heading, label, button;
    private string status;

    internal bool IsMenuOpen => openMenu == this;
    internal WorldItem Item => item;

    internal void Initialize(WorldItem parent, bool vinyl)
    {
        item = parent;
        pickupCollider = GetComponent<BoxCollider>();
        turntable = vinyl;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.minDistance = 1f;
        source.maxDistance = Radius;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.loop = true;
        source.volume = .72f;
        SettingsAudioGain.Bind(source, SettingsAudioChannel.Bgm);
        if (turntable) BindRecordRotor();
        if (isActiveAndEnabled) Players.Add(this);
    }

    private void BindRecordRotor()
    {
        var model = transform.Find("Model_TEMP");
        var record = model != null ? model.Find("Vinyl record") : null;
        if (record == null) return;

        recordRotor = new GameObject("Record rotor").transform;
        recordRotor.SetParent(model, false);
        recordRotor.localPosition = record.localPosition;
        for (int i = model.childCount - 1; i >= 0; i--)
        {
            var part = model.GetChild(i);
            if (part.name is "Vinyl record" or "Record groove" or "Paper record label" or
                "Record label print" or "Turntable platter" or "Spindle")
                part.SetParent(recordRotor, true);
        }
    }

    private void Start()
    {
        actor = FindFirstObjectByType<PlayerInteractor>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private void Update()
    {
        if (source == null) return;
        var keyboard = Keyboard.current;
        if (IsMenuOpen)
        {
            if (keyboard?.escapeKey.wasPressedThisFrame == true || KeyboardBindings.Pressed(KeyboardAction.Inventory) ||
                SettingsController.IsOpen || actor == null ||
                (actor.transform.position - transform.position).sqrMagnitude > 9f)
                Close();
            return;
        }
        if (openMenu != null || actor == null || inventoryToggle == null || inventoryToggle.IsVisible ||
            actor.IsPicking || TownInputLock.IsLocked || SettingsController.IsOpen || DebugPanel_TEMP.BlocksEscape ||
            !KeyboardBindings.Pressed(KeyboardAction.Interact) || FindNearby(actor) != this)
            return;

        if (tracks == null)
        {
            tracks = Resources.LoadAll<AudioClip>(turntable ? "TurntableMusic" : "NutNutMusic");
            Array.Sort(tracks, (a, b) => string.CompareOrdinal(a.name, b.name));
        }
        openMenu = this;
        status = string.Empty;
        TownInputLock.Lock();
        inventoryToggle.SetWorkshopPlacementOpen(true);
    }

    private void LateUpdate()
    {
        if (recordRotor != null && source != null && source.isPlaying && !AudioListener.pause)
            recordRotor.Rotate(Vector3.up, RecordDegreesPerSecond * Time.unscaledDeltaTime, Space.Self);
        if (Players.Count > 0 && Players[0] == this) RefreshMusicMix();
    }

    private static void RefreshMusicMix()
    {
        var listener = Camera.main;
        bool localMusicAudible = false;
        foreach (var player in Players)
        {
            var voice = player.source;
            if (voice == null) continue;
            voice.mute = listener == null ||
                (listener.transform.position - player.transform.position).sqrMagnitude >= Radius * Radius;
            localMusicAudible |= !voice.mute && voice.isPlaying && voice.volume > 0f;
        }
        bool muteSceneBgm = localMusicAudible && !AudioListener.pause && AudioListener.volume > 0f;
        var manager = SoundManager.Instance;
        if (muteSceneBgm && manager != null && mutedManager == manager) return;

        foreach (var (voice, wasMuted) in SceneBgmVoices)
            if (voice != null) voice.mute = wasMuted;
        SceneBgmVoices.Clear();
        mutedManager = null;
        if (!muteSceneBgm || manager == null) return;

        // Muting just the two managed BGM voices leaves the mixer settings and playback time intact.
        foreach (var voice in manager.GetComponents<AudioSource>())
        {
            var group = voice.outputAudioMixerGroup;
            if (group == null || group.name != "BGM") continue;
            SceneBgmVoices.Add((voice, voice.mute));
            voice.mute = true;
        }
        mutedManager = manager;
    }

    internal static InteriorMusicPlayer FindNearby(PlayerInteractor actor)
    {
        if (actor.Target != null)
            return actor.Target.GetComponent<InteriorMusicPlayer>();
        var body = actor.GetComponent<CharacterController>();
        Vector3 origin = body != null ? body.bounds.center : actor.transform.position;
        float best = 1.35f * 1.35f;
        InteriorMusicPlayer nearest = null;
        foreach (var candidate in Players)
        {
            Vector3 point = candidate.pickupCollider != null
                ? candidate.pickupCollider.ClosestPoint(origin) : candidate.transform.position;
            float distance = (point - origin).sqrMagnitude;
            if (distance >= best || RaidUtilityItems.BlockedBetween(origin, point, actor.transform, candidate.transform)) continue;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }

    internal void PlayTrack(int index)
    {
        if (tracks == null || index < 0 || index >= tracks.Length) return;
        source.clip = tracks[index];
        selected = index;
        source.Play();
        status = string.Empty;
    }

    private void Close()
    {
        if (!IsMenuOpen) return;
        openMenu = null;
        if (inventoryToggle != null) inventoryToggle.SetWorkshopPlacementOpen(false);
        TownInputLock.Unlock();
    }

    private void OnEnable()
    {
        if (source != null) Players.Add(this);
    }

    private void OnDisable()
    {
        if (Players.Remove(this)) RefreshMusicMix();
        Close();
    }

    private void OnGUI()
    {
        if (!IsMenuOpen) return;
        var ink = turntable ? new Color(.98f, .88f, .70f) : new Color(.79f, 1f, .93f);
        if (heading == null)
        {
            var font = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle")?.Font;
            heading = new GUIStyle(GUI.skin.label) { font = font, fontSize = 26, fontStyle = FontStyle.Bold };
            label = new GUIStyle(heading) { fontSize = 15, fontStyle = FontStyle.Normal };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            heading.normal.textColor = label.normal.textColor = ink;
        }

        float width = Mathf.Min(turntable ? 570f : 500f, Screen.width - 32f);
        float height = Mathf.Min(495f, Screen.height - 40f);
        var rect = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        Color previous = GUI.color;
        GUI.color = turntable ? new Color(.19f, .09f, .07f) : new Color(.035f, .18f, .17f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = ink;
        GUI.DrawTexture(new Rect(rect.x + 13f, rect.y + 63f, width - 26f, 1f), Texture2D.whiteTexture);
        GUI.color = previous;
        GUILayout.BeginArea(new Rect(rect.x + 18f, rect.y + 12f, width - 36f, height - 24f));
        GUILayout.Label(turntable ? "턴테이블 · 클래식 음반" : "주크박스 · 게임 음악", heading);
        GUILayout.Label(selected < 0 ? "재생할 곡을 선택하세요" : $"재생 중 · {Title(tracks[selected])}", label);
        GUILayout.Space(10f);
        scroll = GUILayout.BeginScrollView(scroll);
        for (int i = 0; i < tracks.Length; i++)
        {
            GUI.color = i == selected ? ink : previous;
            string entry = turntable ? $"{(i + 1):00}     {Title(tracks[i])}" : Title(tracks[i]);
            if (GUILayout.Button(entry, button, GUILayout.Height(turntable ? 33f : 41f))) PlayTrack(i);
        }
        GUI.color = previous;
        if (tracks.Length == 0) GUILayout.Label("등록된 곡이 없어요.", label);
        GUILayout.EndScrollView();
        GUILayout.Label(status ?? string.Empty, label, GUILayout.Height(19f));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("정지", button, GUILayout.Height(31f))) { source.Stop(); selected = -1; }
        if (GUILayout.Button("회수", button, GUILayout.Height(31f)) && !NestInteriorPlacement.TryRecover(item))
            status = "가방에 빈칸이 필요해요.";
        if (GUILayout.Button("닫기", button, GUILayout.Height(31f))) Close();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private static string Title(AudioClip clip) => clip.name switch
    {
        "Music_Bootstrap" => "타이틀",
        "Music_Nest" => "마을과 둥지",
        "Music_HouseRaid_atmos1" => "가정집 약탈",
        "Chopin - NocturneOp9No2" => "Chopin · Nocturne Op. 9 No. 2",
        "Chopin - NocturneOp.9No.3" => "Chopin · Nocturne Op. 9 No. 3",
        "Chopin - NocturneOp27No2" => "Chopin · Nocturne Op. 27 No. 2",
        "Chopin - PolonaiseB.1InGMinor" => "Chopin · Polonaise in G minor, B. 1",
        "Chopin - PolonaiseOp.26No.1" => "Chopin · Polonaise Op. 26 No. 1",
        "Chopin - PolonaiseOp.26No.2" => "Chopin · Polonaise Op. 26 No. 2",
        "Chopin - WaltzB.56InEMinor" => "Chopin · Waltz in E minor, B. 56",
        _ => clip.name
    };
}
