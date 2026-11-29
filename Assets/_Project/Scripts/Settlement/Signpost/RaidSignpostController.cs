using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 마을 이정표에서 약탈 구역을 고른다. 열기: InteractPoint_Signpost의 E 또는 디버그 M 키. 닫기: M, Esc, [닫기].
// 열려 있는 동안 TownInputLock을 정확히 한 번 건다. [출발]을 누르면 OnRaidZoneSelected(id)만 발생한다.
// 씬 전환과 구역 id 전달은 이 이벤트를 받는 TownDayFlow가 GameManager.StartRaid(id)로 한다.
// 표시는 IRaidSignpostView로만 부르므로 RaidSignpostView_TEMP를 다른 구현으로 바꿔도 이 파일은 그대로 둔다.
public class RaidSignpostController : MonoBehaviour
{
    [SerializeField] private RaidZoneData[] zones;
    [Tooltip("IRaidSignpostView를 구현한 컴포넌트(지금은 RaidSignpostView_TEMP).")]
    [SerializeField] private MonoBehaviour view;
    [Tooltip("이정표 상호작용 지점(InteractPoint_Signpost). E로 연다.")]
    [SerializeField] private TownInteractable signpostPoint;
    [Tooltip("상점이 열리면 이정표를 닫아 두 화면이 동시에 열리지 않게 한다(선택).")]
    [SerializeField] private ShopController shop;
    [Tooltip("켜면 밤(EveningSort)에는 E로 말을 걸어도 이정표 UI를 열지 않는다. 밤 대사는 같은 지점의 RentTalk_TEMP(onlyAtNight)가 띄운다.")]
    [SerializeField] private bool blockAtNight = true;

    [Header("문구")]
    [SerializeField] private string difficultyPrefix = "난이도 ";
    [SerializeField] private string profitPrefix = "수익 ";
    [SerializeField] private string lockedLabel = "잠금";

    [Header("TEMP 디버그")]
    [Tooltip("TEMP: M 키로 어디서든 이정표를 열고 닫는다.")]
    [SerializeField] private bool debugToggleKey = true;

    private readonly List<RaidZoneRowData> rows = new List<RaidZoneRowData>();
    private IRaidSignpostView signpostView;
    private bool isOpen;
    private bool holdsLock;
    private int selectedIndex = -1;

    public event Action<string> OnRaidZoneSelected;

    public bool IsOpen => isOpen;

    public void Open()
    {
        // 다른 패널(상점, 디버그 패널)이 열려 있거나 취침 중이면 열지 않는다.
        if (isOpen || signpostView == null || TownInputLock.IsLocked)
        {
            return;
        }

        isOpen = true;
        AcquireLock();
        selectedIndex = -1;
        BuildRows();
        signpostView.SetOpen(true);
        signpostView.ShowZones(rows);
        RefreshSelection();
    }

    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        selectedIndex = -1;
        if (signpostView != null)
        {
            signpostView.SetOpen(false);
        }

        ReleaseLock();
    }

    private void Awake()
    {
        signpostView = view as IRaidSignpostView;
        if (view != null && signpostView == null)
        {
            Debug.LogWarning($"[Signpost] view({view.GetType().Name})가 IRaidSignpostView를 구현하지 않습니다.", this);
        }
    }

    private void OnEnable()
    {
        if (signpostView != null)
        {
            signpostView.ZoneClicked += HandleZoneClicked;
            signpostView.DepartClicked += HandleDepartClicked;
            signpostView.CloseClicked += Close;
            signpostView.SetOpen(false);
        }

        if (signpostPoint != null)
        {
            signpostPoint.OnInteracted += HandleInteracted;
        }
    }

    private void OnDisable()
    {
        Close();
        ReleaseLock();

        if (signpostView != null)
        {
            signpostView.ZoneClicked -= HandleZoneClicked;
            signpostView.DepartClicked -= HandleDepartClicked;
            signpostView.CloseClicked -= Close;
        }

        if (signpostPoint != null)
        {
            signpostPoint.OnInteracted -= HandleInteracted;
        }
    }

    private void Update()
    {
        // 이정표가 열린 채로 상점이 열리면(P 키 등) 이정표를 닫는다.
        if (isOpen && shop != null && shop.IsOpen)
        {
            Close();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (debugToggleKey && keyboard.mKey.wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(Key.M))
        {
            if (isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }
        else if (isOpen && keyboard.escapeKey.wasPressedThisFrame && !DebugPanel_TEMP.BlocksEscape)
        {
            Close();
        }
    }

    private void HandleInteracted(TownInteractable _)
    {
        if (blockAtNight && GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.EveningSort)
        {
            return;
        }

        Open();
    }

    private void HandleZoneClicked(int index)
    {
        if (!isOpen || index < 0 || index >= rows.Count || rows[index].locked)
        {
            return;
        }

        selectedIndex = index;
        RefreshSelection();
    }

    private void HandleDepartClicked()
    {
        if (!isOpen || selectedIndex < 0 || selectedIndex >= rows.Count)
        {
            return;
        }

        RaidZoneData zone = GetZone(selectedIndex);
        if (zone == null || !zone.unlocked)
        {
            return;
        }

        string id = zone.id;
        Close();
        Debug.Log($"[Signpost] Raid zone selected: {id}", this);
        OnRaidZoneSelected?.Invoke(id);
    }

    private void BuildRows()
    {
        rows.Clear();
        if (zones == null)
        {
            return;
        }

        for (int i = 0; i < zones.Length; i++)
        {
            RaidZoneData zone = zones[i];
            if (zone == null)
            {
                continue;
            }

            // 잠긴 구역은 이름·난이도·수익을 보여주지 않는다.
            rows.Add(zone.unlocked
                ? new RaidZoneRowData
                {
                    locked = false,
                    name = zone.displayName,
                    difficultyText = difficultyPrefix + zone.DifficultyLabel,
                    profitText = profitPrefix + zone.ProfitLabel,
                    lockedText = string.Empty
                }
                : new RaidZoneRowData
                {
                    locked = true,
                    name = string.Empty,
                    difficultyText = string.Empty,
                    profitText = string.Empty,
                    lockedText = lockedLabel
                });
        }
    }

    private RaidZoneData GetZone(int rowIndex)
    {
        // rows는 null을 건너뛰고 만들었으므로 같은 순서로 다시 센다.
        int row = 0;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null)
            {
                continue;
            }

            if (row == rowIndex)
            {
                return zones[i];
            }

            row++;
        }

        return null;
    }

    private void RefreshSelection()
    {
        if (signpostView == null)
        {
            return;
        }

        signpostView.ShowSelection(selectedIndex);
        signpostView.SetDepartInteractable(selectedIndex >= 0);
    }

    private void AcquireLock()
    {
        if (holdsLock)
        {
            return;
        }

        holdsLock = true;
        TownInputLock.Lock();
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }
}
