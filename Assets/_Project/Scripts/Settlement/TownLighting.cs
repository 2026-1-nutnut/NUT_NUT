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
    }

    [SerializeField] private Light sun;
    [SerializeField] private Camera targetCamera;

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

    private void Apply(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.MorningNest:
                Apply(day, "Day");
                break;
            case DayPhase.EveningSort:
                Apply(night, "Night");
                break;
        }
    }

    private void Apply(Preset preset, string label)
    {
        if (sun != null)
        {
            sun.color = preset.lightColor;
            sun.intensity = preset.lightIntensity;
            sun.transform.rotation = Quaternion.Euler(preset.lightEuler);
        }

        RenderSettings.ambientMode = preset.ambientMode;
        RenderSettings.ambientLight = preset.ambientColor;

        if (targetCamera != null)
        {
            targetCamera.clearFlags = preset.cameraClearFlags;
            targetCamera.backgroundColor = preset.cameraBackground;
        }

        Debug.Log($"[TownLighting] {label} preset applied", this);
    }
}
