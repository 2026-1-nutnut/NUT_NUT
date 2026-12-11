using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class GameSaveSync : MonoBehaviour
{
    internal static GameSaveSync Current { get; private set; }
    // Local presentation build. Set to false to use the regular save flow.
    internal static bool DemoMode { get; } = true;
    private readonly HashSet<string> seenDemoTutorials = new();
    private const string Guest = "guest";
    private const string ProfileKey = "nutnut.save.profile";
    private const string DeviceKey = "nutnut.save.device";
    private string profile, device, directory, lastWritten, initial;
    private GoogleDriveSave drive;
    private CancellationTokenSource lifetime;
    private CancellationTokenSource signIn;
    private bool busy, changingSlot, unreadable, returning, startedFromTitle;
    private bool finishing, readyToQuit, resumeLoadedGame;
    private float nextLocal, nextCloud;
    private string loadingDestination;
    internal bool Busy => busy || returning || resumeLoadedGame || finishing;
    internal bool CanCancelSignIn => signIn != null && !changingSlot;
    internal bool Linked => drive != null;
    internal bool AccountSlot => profile != Guest;
    internal string Status { get; private set; }
    internal event Action Changed;
    private bool AtTitle => SceneManager.GetActiveScene().name == GameManager.BootstrapSceneName;
    private static PlayerInventory Player => InventoryProvider.Current as PlayerInventory;
    private string PathFor(string slot) => Path.Combine(directory, slot + ".json");
    private string BaselineKey => "nutnut.save.base." + profile;

    internal static bool HasSeenDemoTutorial(string key) => Current != null && Current.seenDemoTutorials.Contains(key);

    internal static void MarkDemoTutorialSeen(string key)
    {
        if (Current != null) Current.seenDemoTutorials.Add(key);
    }

    private void Awake()
    {
        Current = this;
        Application.wantsToQuit += FlushBeforeQuit;
        lifetime = new CancellationTokenSource();
        directory = Path.Combine(Application.persistentDataPath, "Saves");
        if (DemoMode)
        {
            profile = Guest;
            return;
        }
        profile = PlayerPrefs.GetString(ProfileKey, Guest);
        if (profile != Guest && !Guid.TryParseExact(profile, "N", out _)) profile = Guest;
        device = PlayerPrefs.GetString(DeviceKey);
        if (!Guid.TryParseExact(device, "N", out _))
        {
            device = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(DeviceKey, device);
            PlayerPrefs.Save();
        }
    }

    private void Start()
    {
        RememberInitial();
        if (!AccountSlot) return;
        try {
            var token = GoogleLoginVault.Read(profile);
            if (!string.IsNullOrEmpty(token)) drive = new GoogleDriveSave(new GoogleDesktopLogin(token));
            if (drive != null) Run(() => Synchronize(true));
        } catch (Exception e) { SetStatus(e.Message); }
    }

    private void RememberInitial()
    {
        if (initial != null || !AtTitle || Player == null || GameManager.Instance == null) return;
        initial = JsonUtility.ToJson(TownCheckpoint.Capture(GameManager.Instance, Player));
    }

    private void OnDestroy()
    {
        Application.wantsToQuit -= FlushBeforeQuit;
        lifetime.Cancel();
        lifetime.Dispose();
        if (Current == this) Current = null;
    }

    internal bool Resume(ref int day, out DayPhase phase)
    {
        phase = DayPhase.MorningNest;
        if (changingSlot || (busy && AtTitle)) return false;
        try {
            RememberInitial();
            if (DemoMode)
            {
                var fresh = TownCheckpoint.Parse(initial);
                fresh.Prepare(Player ?? throw new InvalidOperationException("가방 준비 중입니다."))();
                RaidQuest_TEMP.Reset();
                TownUnlocks.ResetProgress();
                foreach (var slot in CosmeticLoadout.All.Select(item => item.Key).ToArray())
                    CosmeticLoadout.Unequip(slot);
                day = fresh.day;
                seenDemoTutorials.Clear();
                return true;
            }
            var json = Read(profile);
            if (json == null) {
                TownUnlocks.ResetProgress();
                FishingDay.Restore(day, 0);
                CasinoPlayDay.Restore(day);
                TownIntroCutscene.RestoreProgress(false, 0);
                startedFromTitle = true;
                return true;
            }
            var apply = PrepareLocal(ref json, out var checkpoint);
            apply();
            day = checkpoint.day;
            phase = checkpoint.phase;
            lastWritten = json;
            unreadable = false;
            startedFromTitle = true;
            return true;
        } catch (Exception e) { unreadable = true; SetStatus("불러오기 실패 · " + e.Message); return false; }
    }

    private Action PrepareLocal(ref string json, out TownCheckpoint checkpoint)
    {
        var player = Player ?? throw new InvalidOperationException("가방 준비 중입니다.");
        try {
            checkpoint = TownCheckpoint.Parse(json);
            return checkpoint.Prepare(player);
        } catch (Exception) when (File.Exists(PathFor(profile) + ".bak")) {
            json = File.ReadAllText(PathFor(profile) + ".bak");
            checkpoint = TownCheckpoint.Parse(json);
            var apply = checkpoint.Prepare(player);
            Write(profile, json, PathFor(profile) + ".damaged-" + Guid.NewGuid().ToString("N"));
            SetStatus("이전 로컬 백업을 복구했습니다.");
            return apply;
        }
    }

    internal void SaveTown() => TrySaveTown(false);

    internal void OnLoadingStarted(string destination) => loadingDestination = destination;

    private void LateUpdate()
    {
        if (loadingDestination == null) return;
        bool enteringTown = loadingDestination == GameManager.DefaultSettlementSceneName;
        loadingDestination = null;
        if (returning || resumeLoadedGame) return;
        // Raid extraction and confiscation callbacks finish after the transition request.
        // Capture their result before showing the destination, even if the raid scene is still active.
        TrySaveTown(false, enteringTown);
        if (Linked && lastWritten != null && Digest(lastWritten) != PlayerPrefs.GetString(BaselineKey))
            nextCloud = Time.unscaledTime;
    }

    private bool TrySaveTown(bool manual, bool enteringTown = false)
    {
        if (DemoMode) return false;
        var game = GameManager.Instance;
        if (!startedFromTitle || returning || unreadable || game == null || Player == null || !Player.IsSessionInventory ||
            (!enteringTown && SceneManager.GetActiveScene().name != GameManager.DefaultSettlementSceneName) ||
            game.CurrentPhase is not (DayPhase.MorningNest or DayPhase.EveningSort)) {
            if (manual) SetStatus("게임 시작 후 둥지의 아침·저녁에 저장할 수 있습니다.");
            return false;
        }
        try {
            string json = JsonUtility.ToJson(TownCheckpoint.Capture(game, Player));
            if (json == lastWritten && (!manual || File.Exists(PathFor(profile)))) return true;
            Write(profile, json);
            lastWritten = json;
            nextCloud = Mathf.Min(nextCloud, Time.unscaledTime + 2f);
            return true;
        } catch (Exception e) { SetStatus("로컬 저장 실패 · " + e.Message); return false; }
    }

    internal void SaveGame()
    {
        if (ReportDemoMode() || Busy) return;
        if (unreadable) { SetStatus("저장 파일을 먼저 복구하거나 불러와 주세요."); return; }
        if (AtTitle) {
            if (!File.Exists(PathFor(profile))) { SetStatus("아직 저장할 둥지 기록이 없습니다."); return; }
        } else if (!TrySaveTown(true)) return;

        if (!Linked) { SetStatus("이 기기에 게임 저장 완료"); return; }
        SetStatus("기기 저장 완료 · Drive 동기화 중…");
        Run(() => Synchronize(false), failurePrefix: "기기 저장 완료 · ");
    }

    internal void LoadGame()
    {
        if (ReportDemoMode() || Busy) return;
        SetStatus(Linked ? "Drive에서 불러오는 중…" : "이 기기에서 불러오는 중…");
        Run(LoadCheckpoint, failurePrefix: "불러오기 실패 · ");
    }

    private async Task LoadCheckpoint()
    {
        var scene = SceneManager.GetActiveScene();
        var game = GameManager.Instance;
        if (game == null || !game.TryGetComponent<SceneLoader>(out var loader) || !loader.isActiveAndEnabled ||
            (!AtTitle && !game.CanReturnToTitle)) { SetStatus("씬 전환 후 다시 시도하세요."); return; }
        if (Linked) {
            var file = await drive.Latest(lifetime.Token);
            if (file == null) { SetStatus("이 Google 계정에 저장된 게임이 없습니다."); return; }
            var json = await ReadRemote(drive, file, lifetime.Token);
            if (!SettingsController.IsOpen || SceneManager.GetActiveScene() != scene) {
                SetStatus("불러오기가 취소되었습니다."); return;
            }
            var local = Read(profile);
            if (local != json) {
                ArchiveDivergence(profile, local, PlayerPrefs.GetString(BaselineKey), file.md5Checksum);
                Write(profile, json);
            }
            SetBaseline(file.md5Checksum);
        } else {
            var local = Read(profile);
            if (local == null) { SetStatus("이 기기에 저장된 게임이 없습니다."); return; }
            PrepareLocal(ref local, out _);
        }
        unreadable = false;
        if (!AtTitle) {
            returning = true; // Do not save the outgoing scene over the selected checkpoint.
            if (!game.RequestReturnToTitle()) { returning = false; SetStatus("타이틀에서 다시 시도하세요."); return; }
        }
        resumeLoadedGame = true;
        SettingsController.CloseIfOpen();
    }

    private void Update()
    {
        if (DemoMode) return;
        if (returning && AtTitle) returning = false;
        if (resumeLoadedGame) {
            if (!AtTitle || busy) return;
            resumeLoadedGame = false;
            if (GameManager.Instance.BeginFromTitle()) SetStatus("저장한 게임을 불러왔습니다.");
            else SettingsController.TryOpen();
            return;
        }
        if (Time.unscaledTime >= nextLocal)
        {
            nextLocal = Time.unscaledTime + 2;
            SaveTown();
        }
        if (!finishing && !busy && drive != null && !returning && !unreadable && Time.unscaledTime >= nextCloud)
            Run(() => Synchronize(AtTitle && !SceneLoadingScreen.IsVisible));
    }

    private void OnApplicationPause(bool paused) { if (paused) SaveTown(); }
    private void OnApplicationQuit() => SaveTown();

    private bool FlushBeforeQuit()
    {
        SaveTown();
        if (readyToQuit || drive == null || unreadable || lastWritten == null ||
            Digest(lastWritten) == PlayerPrefs.GetString(BaselineKey)) return true;
        if (!finishing) FinishUpload();
        return false;
    }

    private async void FinishUpload()
    {
        finishing = true;
        try {
            var timeout = Task.Delay(4000, lifetime.Token);
            while (busy && !timeout.IsCompleted) await Task.Delay(50, lifetime.Token);
            if (!busy && !timeout.IsCompleted)
            {
                Run(() => Synchronize(false));
                while (busy && !timeout.IsCompleted) await Task.Delay(50, lifetime.Token);
            }
        } catch (OperationCanceledException) { return; }
        if (this == null) return;
        readyToQuit = true;
        await Task.Yield();
        Application.Quit();
    }

    internal void ConnectOrSync()
    {
        if (ReportDemoMode()) return;
        if (CanCancelSignIn) { CancelSignIn(); return; }
        if (Busy) return;
        SaveTown();
        if (drive != null) Run(() => Synchronize(true));
        else
        {
            var attempt = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            signIn = attempt;
            Run(() => Connect(attempt.Token), attempt);
        }
    }

    internal void CancelSignIn()
    {
        if (!CanCancelSignIn) return;
        var attempt = signIn;
        signIn = null;
        busy = false;
        attempt.Cancel();
        SetStatus(null);
    }

    private async Task Connect(CancellationToken cancel)
    {
        var auth = new GoogleDesktopLogin();
        await auth.SignIn(cancel);
        var connection = new GoogleDriveSave(auth);
        string account = Digest(await connection.Account(cancel));
        var latest = await connection.Latest(cancel);
        string remote = latest == null ? null : await ReadRemote(connection, latest, cancel);
        cancel.ThrowIfCancellationRequested();
        changingSlot = true;
        SaveTown();
        RememberInitial();
        var old = Read(profile);
        if (profile == Guest && old == null && initial != null) { Write(Guest, initial); old = initial; }
        bool switched = profile != account;
        var cached = Read(account);
        string baseHash = PlayerPrefs.GetString("nutnut.save.base." + account);
        // A reconnect with unsent offline progress can upload if the cloud is still at its baseline.
        string chosen = cached ?? (profile == Guest ? old : initial);
        if (remote != null && (cached == null || latest.md5Checksum != baseHash))
        {
            ArchiveDivergence(account, cached, baseHash, latest.md5Checksum);
            chosen = remote;
        }
        if (chosen != null) Write(account, chosen);
        Activate(account, chosen, (switched || remote != null) && old != chosen);
        drive = connection;
        GoogleLoginVault.Store(account, auth.RefreshToken);
        SetBaseline(latest?.md5Checksum ?? "");
        await Synchronize(false);
    }

    private async Task<string> ReadRemote(GoogleDriveSave connection, GoogleDriveSave.FileInfo file, CancellationToken cancel)
    {
        string json = await connection.Download(file, cancel);
        cancel.ThrowIfCancellationRequested();
        if (Digest(json) != file.md5Checksum) throw new IOException("Drive 저장이 변경되었습니다. 다시 동기화하세요.");
        TownCheckpoint.Parse(json).Prepare(Player ?? throw new InvalidOperationException("가방 준비 중입니다."));
        return json;
    }

    internal void Disconnect()
    {
        if (ReportDemoMode() || busy || !AccountSlot) return;
        try {
            SaveTown();
            RememberInitial();
            var guest = Read(Guest) ?? initial;
            if (guest != null) Write(Guest, guest);
            Activate(Guest, guest, true);
            drive = null;
            GoogleLoginVault.Clear();
            SetStatus("로그아웃 · 기기 세이브 사용 중");
        } catch (Exception e) { SetStatus(e.Message); }
    }

    private void Activate(string next, string json, bool reload)
    {
        if (reload && !AtTitle)
        {
            var game = GameManager.Instance;
            if (game == null || !game.CanReturnToTitle) throw new InvalidOperationException("타이틀에서 다시 시도하세요.");
            returning = true;
            SettingsController.CloseIfOpen();
            game.RequestReturnToTitle();
        }
        profile = next;
        lastWritten = json;
        unreadable = false;
        PlayerPrefs.SetString(ProfileKey, profile);
        PlayerPrefs.Save();
    }

    private async Task Synchronize(bool allowDownload)
    {
        var file = await drive.Latest(lifetime.Token);
        string local = Read(profile);
        string hash = local == null ? "" : Digest(local);
        string baseline = PlayerPrefs.GetString(BaselineKey);
        if (file != null && file.md5Checksum != hash && (unreadable || file.md5Checksum != baseline))
        {
            if (!allowDownload || !AtTitle) { SetStatus("다른 기기 저장 발견 · 타이틀에서 동기화하세요."); return; }
            var remote = await ReadRemote(drive, file, lifetime.Token);
            if (!AtTitle) return;
            ArchiveDivergence(profile, local, baseline, file.md5Checksum);
            Write(profile, remote);
            lastWritten = remote;
            unreadable = false;
            SetBaseline(file.md5Checksum);
        }
        else if (local != null && hash != file?.md5Checksum)
        {
            TownCheckpoint.Parse(local).Prepare(Player ?? throw new InvalidOperationException("가방 준비 중입니다."));
            await drive.UploadCheckpoint(device, local, lifetime.Token);
            SetBaseline(hash);
        }
        else if (file != null) SetBaseline(hash);
        SetStatus("Google Drive 동기화 완료");
    }

    private void ArchiveDivergence(string slot, string local, string baseline, string remote)
    {
        if (local == null || Digest(local) == baseline || Digest(local) == remote) return;
        Write(slot + "-conflict-" + Guid.NewGuid().ToString("N"), local);
    }

    private void SetBaseline(string hash)
    {
        PlayerPrefs.SetString(BaselineKey, hash);
        PlayerPrefs.Save();
    }

    private async void Run(Func<Task> operation, CancellationTokenSource attempt = null, string failurePrefix = "")
    {
        bool IsCurrent() => this != null && (attempt == null || signIn == attempt);
        busy = true;
        Changed?.Invoke();
        try { await operation(); }
        catch (OperationCanceledException) { if (IsCurrent()) SetStatus(failurePrefix + "연결 시간이 만료되었거나 취소되었습니다."); }
        catch (Exception e) { if (IsCurrent()) SetStatus(failurePrefix + e.Message); }
        finally {
            if (IsCurrent()) {
                signIn = null;
                busy = changingSlot = false;
                nextCloud = Time.unscaledTime + 20;
                Changed?.Invoke();
            }
            attempt?.Dispose();
        }
    }

    private void SetStatus(string text) { Status = text; Changed?.Invoke(); }

    private bool ReportDemoMode()
    {
        if (!DemoMode) return false;
        SetStatus("시연 모드에서는 게임 진행을 저장하거나 불러오지 않습니다.");
        return true;
    }

    private string Read(string slot) => File.Exists(PathFor(slot)) ? File.ReadAllText(PathFor(slot)) : null;
    private void Write(string slot, string json, string backup = null)
    {
        Directory.CreateDirectory(directory);
        string path = PathFor(slot), temp = path + ".tmp";
        File.WriteAllText(temp, json, new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(temp, path, backup ?? path + ".bak");
        else File.Move(temp, path);
    }

    private static string Digest(string value)
    {
        using var md5 = MD5.Create();
        return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
    }
}
