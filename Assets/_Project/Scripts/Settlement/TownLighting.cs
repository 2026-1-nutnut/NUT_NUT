using System;
using UnityEngine;
using UnityEngine.Rendering;

// 마을(03_Settlement)의 낮·밤 조명. MorningNest = 낮, EveningSort = 밤.
// 씬이 열릴 때 현재 단계로 바로 적용하고 GameManager.OnPhaseChanged로 바꾼다.
// Sleep은 암전 중이고 같은 프레임에 MorningNest가 되므로 따로 다루지 않는다(NightRaid는 마을에 없음).
// 이 씬의 Directional Light와 메인 카메라, 이 씬이 열려 있는 동안의 RenderSettings만 바꾼다.
public class TownLighting : MonoBehaviour
{
    [Serializable]
    public struct Preset
    {
        public Color lightColor;
        [Min(0f)] public float lightIntensity;
        public Vector3 lightEuler;
        [Tooltip("Skybox면 스카이박스로 환경광을 받고, Flat이면 ambientColor를 쓴다.")]
        public AmbientMode ambientMode;
        public Color ambientColor;
        [Tooltip("Skybox면 스카이박스를 그리고, SolidColor면 cameraBackground로 채운다.")]
        public CameraClearFlags cameraClearFlags;
        public Color cameraBackground;
        public Material skybox;
        public Color horizonBounce;
        public Color groundBounce;
        [Range(0f, 1f)] public float reflections;
    }

    [Serializable]
    private struct Fixture
    {
        public Light lamp;
        [Min(0f)] public float morning;
        [Min(0f)] public float evening;
    }

    [SerializeField] private Light sun;
    [SerializeField] private Camera targetCamera;
    [Tooltip("프리셋이 하늘을 지정하지 않을 때 환경 반사에 사용할 씬의 기본 스카이박스입니다.")]
    [SerializeField] private Material fallbackSkybox;
    [SerializeField] private Fixture[] fixtures = Array.Empty<Fixture>();

    [Tooltip("MorningNest. 기존 씬 값 그대로.")]
    [SerializeField] private Preset day = new Preset
    {
        lightColor = new Color(1f, 0.957f, 0.839f),
        lightIntensity = 1f,
        lightEuler = new Vector3(50f, 330f, 0f),
        ambientMode = AmbientMode.Skybox,
        ambientColor = new Color(0.212f, 0.227f, 0.259f),
        cameraClearFlags = CameraClearFlags.Skybox,
        cameraBackground = new Color(0.192f, 0.302f, 0.475f, 0f)
    };

    [Tooltip("EveningSort. 시작값은 지시서 값, 플레이하며 조정한다.")]
    [SerializeField] private Preset night = new Preset
    {
        lightColor = new Color(0.55f, 0.62f, 0.85f),
        lightIntensity = 0.15f,
        lightEuler = new Vector3(50f, 330f, 0f),
        ambientMode = AmbientMode.Flat,
        ambientColor = new Color(0.08f, 0.10f, 0.18f),
        cameraClearFlags = CameraClearFlags.SolidColor,
        cameraBackground = new Color(0.03f, 0.04f, 0.08f)
    };

    private GameManager subscribedManager;
    private bool isEvening;
    internal bool ShowsEvening => isEvening;

    internal void RefreshSky()
    {
        var preset = isEvening ? night : day;
        var sky = preset.skybox ? preset.skybox : fallbackSkybox;
        if (isEvening && NestInteriorPlacement.HasStarryPainting)
        {
            var painted = Resources.Load<Material>("NestStarryNightSky");
            if (painted != null) sky = painted;
        }
        if (sky != null) RenderSettings.skybox = sky;
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        Subscribe();

        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[TownLighting] GameManager.Instance가 없습니다. 낮 조명으로 둡니다.", this);
            Apply(DayPhase.MorningNest);
            return;
        }

        Apply(manager.CurrentPhase);
#if UNITY_EDITOR
        DebugLightingPreview_TEMP.ApplyReturnPreview(gameObject.scene);
#endif
    }

    private void OnDisable()
    {
        if (subscribedManager != null)
        {
            subscribedManager.OnPhaseChanged -= Apply;
            subscribedManager = null;
        }
    }

    private void Subscribe()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager == subscribedManager)
        {
            return;
        }

        if (subscribedManager != null)
        {
            subscribedManager.OnPhaseChanged -= Apply;
        }

        subscribedManager = manager;
        subscribedManager.OnPhaseChanged += Apply;
    }

    internal void Apply(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.MorningNest:
                Apply(day, false);
                break;
            case DayPhase.EveningSort:
                Apply(night, true);
                break;
        }
    }

    private void Apply(Preset preset, bool evening)
    {
        isEvening = evening;
        RefreshSky();
        if (sun != null)
        {
            sun.color = preset.lightColor;
            sun.intensity = preset.lightIntensity;
            sun.transform.rotation = Quaternion.Euler(preset.lightEuler);
        }

        RenderSettings.ambientMode = preset.ambientMode;
        if (preset.skybox)
        {
            RenderSettings.ambientSkyColor = preset.ambientColor;
            RenderSettings.ambientEquatorColor = preset.horizonBounce;
            RenderSettings.ambientGroundColor = preset.groundBounce;
            RenderSettings.reflectionIntensity = preset.reflections;
        }
        else
        {
            RenderSettings.ambientLight = preset.ambientColor;
        }

        foreach (var fixture in fixtures)
        {
            if (!fixture.lamp) continue;
            fixture.lamp.intensity = evening ? fixture.evening : fixture.morning;
            fixture.lamp.enabled = fixture.lamp.intensity > 0f;
        }

        if (targetCamera != null)
        {
            targetCamera.clearFlags = preset.cameraClearFlags;
            targetCamera.backgroundColor = preset.cameraBackground;
        }

        Debug.Log(evening ? "[TownLighting] Evening" : "[TownLighting] Morning", this);
    }
}
