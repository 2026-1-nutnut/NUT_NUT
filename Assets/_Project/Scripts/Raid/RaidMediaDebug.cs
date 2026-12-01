using UnityEngine;

[DisallowMultipleComponent]
public sealed class RaidMediaDebug : MonoBehaviour
{
    internal static bool CoversRightHud { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private enum Status { Connected, Playing, Missing, Disabled }

    private readonly struct Row
    {
        public readonly string Label;
        public readonly string Detail;
        public readonly Status State;

        public Row(string label, string detail, Status state)
        {
            Label = label;
            Detail = detail;
            State = state;
        }
    }

    [SerializeField] private bool openOnWideScreens = true;

    private const float RowHeight = 34f;
    private const float Margin = 12f;
    private readonly System.Collections.Generic.List<Row> rows = new();
    private bool? openOverride;
    private float refreshAt;
    private PlayerController controlsPlayer;
    private Vector2 scroll;
    private GUIStyle labelStyle;
    private GUIStyle detailStyle;
    private GUIStyle statusStyle;
    private GUIStyle headingStyle;

    private static bool IsCompact => Screen.safeArea.width < 680f;
    private bool IsOpen => openOverride ?? (openOnWideScreens && !IsCompact);

    private void OnDisable() => CoversRightHud = false;

    private void Update()
    {
        if (controlsPlayer == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null && player.SupportsRaidLocomotion && player.gameObject.scene == gameObject.scene)
                controlsPlayer = player;
        }
        CoversRightHud = IsOpen && IsCompact;
        if (!IsOpen || Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + 0.5f;
        Refresh();
    }

    private void Toggle()
    {
        openOverride = !IsOpen;
        CoversRightHud = IsOpen && IsCompact;
        if (IsOpen) refreshAt = 0f;
    }

    private void Refresh()
    {
        rows.Clear();

        AudioSource music = null;
        AudioSource ambience = null;
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.clip == null) continue;
            bool inRaid = source.gameObject.scene == gameObject.scene;
            string bus = source.outputAudioMixerGroup != null ? source.outputAudioMixerGroup.name : "";
            bool musicBus = string.Equals(bus, "BGM", System.StringComparison.OrdinalIgnoreCase);
            if ((musicBus && (inRaid || source.GetComponent<SoundManager>() != null)) ||
                (inRaid && source.loop && source.spatialBlend < 0.5f))
                music = PreferPlaying(music, source);
            else if (inRaid && source.loop && source.spatialBlend >= 0.5f)
                ambience = PreferPlaying(ambience, source);
        }
        AddSource("배경음악", music, "레이드 BGM 클립 없음");
        AddSource("공간 환경음", ambience, "반복 3D 환경음 클립 없음");
        AddBackground(Camera.main);
        var lighting = RaidLighting.Current;
        if (lighting != null)
            rows.Add(new Row("조명 모드", lighting.CurrentMode == RaidLighting.Mode.Night
                ? "밤 · 켜진 층 " + LitFloorsText(lighting) : "낮 · 실내등 꺼짐", Status.Connected));

        var player = FindFirstObjectByType<PlayerController>();
        var equipment = player != null ? player.GetComponent<ItemEquipment>() : null;
        var steps = equipment != null && equipment.Equipped != null ? equipment.Equipped.footstepClip : null;
        var defaultStep = Resources.Load<AudioClip>("WalkSfx/Footsteps_Tile_Walk_01");
        AddClip("다람쥐 발소리", equipment, steps != null ? steps : defaultStep,
            equipment != null ? equipment.GetComponent<AudioSource>() : null, needsSource: true);
        AddResource("점프·착지", player, "JumpSfx/Footsteps_Tile_Jump_Start_01", "Tile 점프·착지");
        var raidSfx = FindFirstObjectByType<RaidSfx>();
        AddResource("벽타기", raidSfx, "RaidSfx/sfx_woodHit", "벽타기 동작");
        AddResource("아이템 줍기", raidSfx, "RaidSfx/sfx_impact_generic_light_01", "줍기 완료");
        AddResource("가구 밀기", raidSfx, "RaidSfx/sfx_dragFurniture1", "가구 이동 중");
        AddResource("문 열기", raidSfx, "RaidSfx/sfx_doorOpen", "문 열기");

        var resident = FindFirstObjectByType<NpcBrain>();
        var npcSteps = resident != null ? resident.GetComponent<NpcFootsteps>() : null;
        AddClip("집주인 발소리", npcSteps, ReadFirstClip(npcSteps, "stepClips"));
        AddClip("집주인 문 닫기", npcSteps, ReadFirstClip(npcSteps, "doorCloseClips"));
        AddClip("집주인 의심 경고 (?)", resident, ReadClip(resident, "noticeCue"));
        AddResource("집주인 발견 경고 (!)", FindFirstObjectByType<ThreatHud>(),
            "RaidSfx/sfx_maleFind", "느낌표 표시 시 1회");
        AddMissing("집주인 잡기 준비", "접촉 즉시 잡기 방식");
        AddResource("잡힘", raidSfx, "RaidSfx/sfx_maleCatch", "잡기 성공");
        AddResource("던지기", raidSfx, "RaidSfx/sfx_maleThrow", "던지기");

        var dog = FindFirstObjectByType<DogBrain>();
        AddClip("강아지 짖기", dog, ReadClip(dog, "barkClip"),
            dog != null ? dog.GetComponent<AudioSource>() : null, needsSource: true);
        AddResource("타이머 30초 경고", raidSfx, "RaidSfx/sfx_impact_bell_heavy_01", "30초 도달 시 1회");
    }

    private static AudioSource PreferPlaying(AudioSource current, AudioSource candidate)
    {
        return current == null || (!current.isPlaying && (candidate.isPlaying ||
            (!current.isActiveAndEnabled && candidate.isActiveAndEnabled))) ? candidate : current;
    }

    private void AddSource(string label, AudioSource source, string missing)
    {
        if (source == null) { AddMissing(label, missing); return; }
        AddClip(label, source, source.clip, source);
    }

    private void AddBackground(Camera camera)
    {
        const string label = "화면 배경";
        if (camera == null) { AddMissing(label, "MainCamera 없음"); return; }
        if (camera.clearFlags == CameraClearFlags.Skybox)
        {
            var cameraSkybox = camera.GetComponent<Skybox>();
            Material sky = cameraSkybox != null && cameraSkybox.isActiveAndEnabled && cameraSkybox.material != null
                ? cameraSkybox.material : RenderSettings.skybox;
            if (sky != null)
                rows.Add(new Row(label, "스카이박스 · " + sky.name, Status.Connected));
            else
                rows.Add(new Row(label, "카메라 배경색 · #" + ColorUtility.ToHtmlStringRGB(camera.backgroundColor), Status.Connected));
        }
        else if (camera.clearFlags == CameraClearFlags.SolidColor)
            rows.Add(new Row(label, "카메라 배경색 · #" + ColorUtility.ToHtmlStringRGB(camera.backgroundColor), Status.Connected));
        else AddMissing(label, "이 카메라에 직접 지정된 배경 없음");
    }

    private void AddClip(string label, Behaviour owner, AudioClip clip, AudioSource source = null, bool needsSource = false)
    {
        if (owner == null) { AddMissing(label, "재생 컴포넌트 없음"); return; }
        if (clip == null) { AddMissing(label, "효과음 클립 없음"); return; }
        if (needsSource && source == null) { AddMissing(label, "오디오 소스 없음"); return; }

        Status state = !owner.isActiveAndEnabled || (source != null && (!source.isActiveAndEnabled || source.mute))
            ? Status.Disabled
            : source != null && source.isPlaying ? Status.Playing : Status.Connected;
        rows.Add(new Row(label, clip.name, state));
    }

    private void AddMissing(string label, string detail) => rows.Add(new Row(label, detail, Status.Missing));

    private void AddResource(string label, Behaviour owner, string path, string detail)
    {
        if (owner == null || SoundManager.Instance == null || Resources.Load<AudioClip>(path) == null)
        {
            AddMissing(label, "재생 구성 또는 클립 없음");
            return;
        }
        rows.Add(new Row(label, detail, owner.isActiveAndEnabled ? Status.Connected : Status.Disabled));
    }

    private static string LitFloorsText(RaidLighting lighting)
    {
        if (lighting.AllLit) return "전체";
        string text = "";
        if ((lighting.LitFloors & 2) != 0) text += "1층 ";
        if ((lighting.LitFloors & 4) != 0) text += "2층";
        return text.Length > 0 ? text.Trim() : "없음(수면등만)";
    }

    // Debug-only reads of the clip slots used by the existing playback code.
    private static AudioClip ReadClip(Behaviour owner, string field)
    {
        if (owner == null) return null;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        return owner.GetType().GetField(field, flags)?.GetValue(owner) as AudioClip;
    }

    private static AudioClip ReadFirstClip(Behaviour owner, string field)
    {
        if (owner == null) return null;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var clips = owner.GetType().GetField(field, flags)?.GetValue(owner) as AudioClip[];
        if (clips != null) foreach (var clip in clips) if (clip != null) return clip;
        return null;
    }

    private void OnGUI()
    {
        Rect safe = Screen.safeArea;
        float width = Mathf.Min(300f, safe.width - 2f * Margin);
        if (width < 100f || safe.height < 76f) return;
        bool compact = IsCompact;
        bool open = IsOpen;
        float top = open && compact ? 48f : Margin;
        float availableHeight = safe.height - top - 76f;
        float x = safe.xMin + Margin;
        float y = Screen.height - safe.yMax + top;

        int originalDepth = GUI.depth;
        GUI.depth = -5;
        if (!open || availableHeight < 40f)
        {
            float buttonWidth = Mathf.Min(148f, safe.width * 0.5f - 52f - Margin);
            string wording = buttonWidth >= 126f ? "사운드·배경" : buttonWidth >= 69f ? "소리 점검" : "열기";
            float openWidth = Mathf.Clamp(buttonWidth, 36f, width);
            if (GUI.Button(new Rect(x, y, openWidth, 28f), wording)) Toggle();
            DrawDayNightToggle(new Rect(x + openWidth + 6f, y, 64f, 28f));
            GUI.depth = originalDepth;
            return;
        }

        labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
        detailStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 11, clipping = TextClipping.Clip };
        statusStyle ??= new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleRight };
        headingStyle ??= new GUIStyle(labelStyle) { fontSize = 15, alignment = TextAnchor.MiddleLeft };

        const float titleHeight = 35f;
        float header = controlsPlayer != null ? titleHeight + 28f : titleHeight;
        float height = Mathf.Min(availableHeight, header + rows.Count * RowHeight + 9f);
        var panel = new Rect(x, y, width, height);
        var originalColor = GUI.color;
        GUI.color = new Color(0.09f, 0.12f, 0.15f, 0.96f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = originalColor;
        GUI.Box(panel, GUIContent.none);
        GUI.BeginGroup(panel);
        GUI.Label(new Rect(10f, 0f, width - 140f, titleHeight), "사운드·배경 연결", headingStyle);
        DrawDayNightToggle(new Rect(width - 125f, 7f, 62f, 22f));
        if (GUI.Button(new Rect(width - 57f, 7f, 49f, 22f), "접기")) Toggle();
        if (controlsPlayer != null && GUI.Button(new Rect(10f, titleHeight, width - 20f, 23f), controlsPlayer.RaidControlModeLabel))
            controlsPlayer.ToggleRaidLocomotion();
        if (height > header + 5f)
        {
            float viewHeight = height - header - 5f;
            float contentHeight = rows.Count * RowHeight;
            float lineWidth = width - 20f - (contentHeight > viewHeight ? 16f : 0f);
            scroll = GUI.BeginScrollView(new Rect(9f, header, width - 17f, viewHeight), scroll,
                new Rect(0f, 0f, lineWidth, contentHeight));
            for (int i = 0; i < rows.Count; i++) DrawRow(rows[i], i * RowHeight, lineWidth);
            GUI.EndScrollView();
        }
        GUI.EndGroup();
        GUI.depth = originalDepth;
    }

    // Switches the raid house between day and night lighting (RaidLighting).
    private static void DrawDayNightToggle(Rect rect)
    {
        var lighting = RaidLighting.Current;
        if (lighting == null) return;
        bool night = lighting.CurrentMode == RaidLighting.Mode.Night;
        if (GUI.Button(rect, night ? "밤 → 낮" : "낮 → 밤")) lighting.Toggle();
    }

    private void DrawRow(Row row, float y, float width)
    {
        GUI.Label(new Rect(0f, y, width - 62f, 18f), row.Label, labelStyle);
        GUI.Label(new Rect(0f, y + 16f, width, 17f), row.Detail, detailStyle);
        var original = GUI.contentColor;
        GUI.contentColor = row.State switch
        {
            Status.Missing => new Color(1f, 0.77f, 0.42f),
            Status.Disabled => new Color(0.74f, 0.80f, 0.85f),
            _ => new Color(0.53f, 0.9f, 0.72f)
        };
        string state = row.State switch
        {
            Status.Playing => "재생 중",
            Status.Connected => "연결됨",
            Status.Disabled => "비활성",
            _ => "미연결"
        };
        GUI.Label(new Rect(width - 63f, y, 63f, 18f), state, statusStyle);
        GUI.contentColor = original;
    }
#endif
}
