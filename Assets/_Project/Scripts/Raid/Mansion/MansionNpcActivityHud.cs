using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(Canvas), typeof(MansionNpcDirector))]
public sealed class MansionNpcActivityHud : MonoBehaviour
{
    private const float RefreshInterval = 0.2f;

    [Serializable]
    private sealed class Row
    {
        public MansionResident resident;
        public Text status;
        public Text location;
        public Text detail;
    }

    [SerializeField] private bool showActivityPanel;
    [SerializeField] private RectTransform safeAreaRoot;
    [SerializeField] private Row[] rows;

    private MansionNpcDirector director;
    private Rect safeArea;
    private Vector2Int screenSize;
    private float refreshAt;

    private void Awake() => director = GetComponent<MansionNpcDirector>();

    private void OnEnable()
    {
        if (safeAreaRoot != null) safeAreaRoot.gameObject.SetActive(showActivityPanel);
        refreshAt = 0f;
    }

    private void OnDisable()
    {
        if (safeAreaRoot != null) safeAreaRoot.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!showActivityPanel || safeAreaRoot == null || rows == null) return;

        var size = new Vector2Int(Screen.width, Screen.height);
        if (size.x > 0 && size.y > 0 && (screenSize != size || safeArea != Screen.safeArea))
        {
            screenSize = size;
            safeArea = Screen.safeArea;
            safeAreaRoot.anchorMin = new Vector2(safeArea.xMin / size.x, safeArea.yMin / size.y);
            safeAreaRoot.anchorMax = new Vector2(safeArea.xMax / size.x, safeArea.yMax / size.y);
        }

        if (Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + RefreshInterval;
        foreach (var row in rows)
            if (row != null && row.status != null && row.location != null && row.detail != null)
                Refresh(row);
    }

    private void Refresh(Row row)
    {
        var brain = director.BrainFor(row.resident);
        if (brain == null)
        {
            row.status.text = "미연결";
            row.location.text = "NPC 배치 후 행동 표시";
            row.detail.text = "";
            return;
        }

        var target = brain.Target;
        string room = MansionNpcRoutine.RoomName(brain.CurrentRoom);
        row.location.text = room ?? "위치 확인 대기";
        if (!brain.isActiveAndEnabled)
        {
            row.status.text = "비활성";
            row.detail.text = "";
            return;
        }

        row.status.text = brain.IsAcornStunned ? "기절" : brain.StateName switch
        {
            "Sleep" => "수면",
            "Move" or "Arrive" => "이동",
            "Door" => "문 통과",
            "Perform" => "행동 중",
            "Investigate" => "소음 조사",
            "Chase" => "추격",
            "Search" => "수색",
            "Hold" => "포획",
            "Recover" => "회복",
            "Think" => director.HasRoutineSpots(row.resident) ? "대기" : "행동 포인트 대기",
            _ => "준비"
        };
        if (target == null)
        {
            row.detail.text = "";
            return;
        }

        string activity = MansionNpcRoutine.ActivityName(target.ActivityId);
        string destination = MansionNpcRoutine.RoomName(target.Room);
        row.detail.text = destination == null || room == destination
            ? activity : $"→ {destination} · {activity}";
    }
}
