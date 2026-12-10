using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace NutNut.Multiplayer
{
    internal sealed partial class RelayRoomConnection : IRoomConnection, IRoomRoster
    {
        private const string SelectionKey = "nutnut.rules.v1";
        private const string NicknameKey = "nutnut.nickname";
        private const string AcknowledgeMessage = "NutNut.MapReady.v1";
        private readonly Dictionary<ulong, RoomSelection> acknowledgements = new();
        private readonly IReadOnlyList<MultiplayerMapDefinition> maps = MultiplayerMapCatalog.Load();
        private ISession session;
        private NetworkManager network;
        private Task closing = Task.CompletedTask;
        private bool disposed;
        private bool originalHost;
        private bool closingAdmissions;
        private const int SessionReadIntervalMs = 1100;
        private double nextSessionRead;

        public event Action Changed;
        public bool IsHost => IsOpen && originalHost && session.IsHost;
        public bool IsOpen => session != null;
        public bool IsBusy { get; private set; }
        public bool IsLocked => session?.IsLocked ?? false;
        public string Code => session?.Code;
        public int PlayerCount => session?.PlayerCount ?? 0;
        public int ReadyPlayerCount
        {
            get
            {
                if (!IsHost || network == null || !network.IsHost || !IsSupported(Selection)) return 0;
                var connected = network.ConnectedClientsIds;
                // Wait for session membership to catch up before treating a full lobby as ready.
                if (connected.Count > PlayerCount) return 0;
                return connected.Count(id => id == NetworkManager.ServerClientId ||
                    acknowledgements.TryGetValue(id, out var confirmed) && confirmed.Equals(Selection));
            }
        }
        public RoomSelection Selection { get; private set; }
        public IReadOnlyList<string> PlayerLabels
        {
            get
            {
                if (session == null) return Array.Empty<string>();
                var ordered = session.Players.OrderByDescending(p => p.Id == session.Host)
                    .ThenBy(p => p.Id, StringComparer.Ordinal);
                return ordered.Select((player, i) =>
                {
                    string nickname = player.Properties != null && player.Properties.TryGetValue(NicknameKey, out var property)
                        ? MultiplayerNickname.Normalize(property?.Value) : null;
                    if (string.IsNullOrEmpty(nickname)) nickname = $"참가자 {i + 1}";
                    if (player.Id == session.Host) nickname += " (방장)";
                    if (player.Id == session.CurrentPlayer.Id) nickname += " (나)";
                    return nickname;
                }).ToArray();
            }
        }

#if NUTNUT_MULTIPLAYER
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            MultiplayerRoomServices.Create = () => new RelayRoomConnection();
            MultiplayerRoomServices.StartRound = (room, selection) =>
                ((RelayRoomConnection)room).StartRoundAsync(selection);
        }
#endif

        public Task HostAsync(RoomSelection initial)
        {
            if (!IsSupported(initial) || initial.Revision != 1)
                throw new ArgumentException("시작할 수 없는 맵 또는 방 설정입니다.");

            var options = new SessionOptions { MaxPlayers = 4, IsPrivate = true };
            AddLocalNickname(options);
            options.SessionProperties.Add(SelectionKey, ToProperty(initial));
            return OpenAsync(true, async () => await MultiplayerService.Instance.CreateSessionAsync(
                options.WithRelayNetwork().WithNetworkOptions(Dtls())));
        }

        public Task JoinAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("참가 코드를 입력하세요.");
            var options = new JoinSessionOptions();
            AddLocalNickname(options);
            return OpenAsync(false, () => MultiplayerService.Instance.JoinSessionByCodeAsync(
                code.Trim(), options.WithNetworkOptions(Dtls())));
        }

        private static void AddLocalNickname(BaseSessionOptions options) =>
            options.PlayerProperties[NicknameKey] = new PlayerProperty(MultiplayerNickname.Local, VisibilityPropertyOptions.Member);

        private static NetworkOptions Dtls() => new NetworkOptions { RelayProtocol = RelayProtocol.DTLS };

        private async Task OpenAsync(bool asHost, Func<Task<ISession>> connect)
        {
            if (IsOpen) throw new InvalidOperationException("먼저 현재 방에서 나가세요.");
            BeginOperation();
            try
            {
                await closing;
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                ThrowIfDisposed();
                if (NetworkManager.Singleton != null)
                    throw new InvalidOperationException("다른 네트워크 연결이 사용 중입니다.");

                var root = new GameObject("NutNut Multiplayer Network");
                root.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(root);
                network = root.AddComponent<NetworkManager>();
                network.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = root.AddComponent<UnityTransport>(),
                    EnableSceneManagement = true,
                    ProtocolVersion = 3,
                    ConnectionApproval = true,
                    TickRate = 30,
                    LoadSceneTimeOut = 45
                };
                root.SetActive(true);
                originalHost = asHost;
                if (asHost) network.ConnectionApprovalCallback = ApproveConnection;
                session = await connect();
                ThrowIfDisposed();
                if (session.IsHost != asHost || !network.IsConnectedClient)
                    throw new InvalidOperationException("게임 연결을 완료하지 못했습니다.");
                Selection = ReadSelection(session);
                if (!Selection.IsValid)
                    throw new InvalidOperationException("호환되는 멀티플레이 방 설정을 찾을 수 없습니다.");
                Subscribe();
                SendAcknowledgement();
            }
            catch (Exception error)
            {
                var notice = asHost ? null : RelayJoinErrors.Describe(error, network?.DisconnectReason);
                await CloseAsync();
                if (notice != null)
                {
                    Debug.LogWarning($"멀티플레이 참가 실패 ({error.GetType().Name})");
                    throw new InvalidOperationException(notice);
                }
                throw;
            }
            finally { EndOperation(); }
        }

        public async Task SelectAsync(RoomSelection next)
        {
            RequireHost();
            if (IsLocked || !IsSupported(next) || next.Revision != Selection.Revision + 1)
                throw new InvalidOperationException("현재 방 설정에서 선택을 변경할 수 없습니다.");
            BeginOperation();
            try
            {
                var host = session.AsHost();
                host.SetProperty(SelectionKey, ToProperty(next));
                await host.SavePropertiesAsync();
                EnsureCurrent(host);
                Selection = next;
            }
            catch
            {
                await RecoverSessionStateAsync();
                throw;
            }
            finally { EndOperation(); }
        }

        public async Task<RoomSelection> LockForStartAsync()
        {
            RequireHost();
            if (IsLocked) throw new InvalidOperationException("이미 시작한 방입니다.");
            BeginOperation();
            closingAdmissions = true;
            var host = session.AsHost();
            try
            {
                await RefreshRoomAsync(host);
                var selected = ReadSelection(host);
                var expectedConnections = ReadyRoster(selected);
                var expectedMembers = host.Players.Select(p => p.Id).ToHashSet();
                await RunRoomRequestAsync(host, () => SetLockAsync(host, true));
                await RefreshRoomAsync(host);
                if (!host.IsLocked || !ReadSelection(host).Equals(selected) ||
                    !expectedConnections.SetEquals(ReadyRoster(selected)) ||
                    !expectedMembers.SetEquals(host.Players.Select(p => p.Id)))
                    throw new InvalidOperationException("참가자 또는 맵이 변경됐습니다. 다시 시작하세요.");
                frozenConnections = expectedConnections;
                return selected;
            }
            catch
            {
                if (session == host && host.IsLocked)
                {
                    try { await RunRoomRequestAsync(host, () => SetLockAsync(host, false)); }
                    catch { await CloseAsync(); }
                }
                throw;
            }
            finally
            {
                closingAdmissions = false;
                EndOperation();
            }
        }

        private Task RefreshRoomAsync(ISession expected)
        {
            // MPS limits Get Session to one request per second per player.
            return RunRoomRequestAsync(expected, async () =>
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (nextSessionRead > now)
                    await Task.Delay((int)Math.Ceiling((nextSessionRead - now) * 1000));
                EnsureCurrent(expected);
                nextSessionRead = Time.realtimeSinceStartupAsDouble + SessionReadIntervalMs / 1000d;
                await expected.RefreshAsync();
            });
        }

        private async Task RunRoomRequestAsync(ISession expected, Func<Task> request)
        {
            for (int attempt = 0; ; attempt++)
            {
                EnsureCurrent(expected);
                try
                {
                    await request();
                    EnsureCurrent(expected);
                    return;
                }
                catch (SessionException error) when (error.Error == SessionError.RateLimitExceeded)
                {
                    // MPS does not retain the Lobby response's Retry-After header.
                    if (attempt == 2)
                        throw new InvalidOperationException("방 서비스의 요청 한도에 도달했습니다. 잠시 뒤 다시 시도하세요.");
                    await Task.Delay(SessionReadIntervalMs * (attempt + 1));
                }
            }
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.Reason = closingAdmissions || IsLocked ? RelayJoinErrors.Locked :
                network.ConnectedClientsIds.Count >= 4 ? RelayJoinErrors.Full : null;
            response.Approved = response.Reason == null;
            response.CreatePlayerObject = false;
        }

        public async Task UnlockAsync()
        {
            RequireHost();
            BeginOperation();
            var host = session.AsHost();
            try
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        await SetLockAsync(host, false);
                        EnsureCurrent(host);
                        return;
                    }
                    catch
                    {
                        // A lost response can follow a successful save. Read the cloud
                        // state before retrying so the local setter cannot imply success.
                        await RefreshRoomAsync(host);
                        if (!host.IsLocked) return;
                        if (attempt == 1) throw;
                    }
                }
            }
            catch
            {
                if (session != host) throw;
                const string message = "대기실 잠금을 해제할 수 없어 방을 닫았습니다. 새 방을 만들거나 코드로 참가하세요.";
                MultiplayerRoomServices.ReturnNotice = message;
                await CloseAsync();
                throw new InvalidOperationException(message);
            }
            finally { EndOperation(); }
        }

        private static async Task SetLockAsync(IHostSession host, bool value)
        {
            host.IsLocked = value;
            await host.SavePropertiesAsync();
        }

        private HashSet<ulong> ReadyRoster(RoomSelection selected)
        {
            if (network == null || !network.IsHost || !IsSupported(selected) ||
                !selected.Equals(Selection) || session.PlayerCount < 2 || session.PlayerCount > 4 ||
                network.ConnectedClientsIds.Count != session.PlayerCount)
                throw new InvalidOperationException("2~4명의 게임 연결을 기다려 주세요.");

            var ids = new HashSet<ulong>(network.ConnectedClientsIds);
            foreach (var id in ids)
            {
                if (id == NetworkManager.ServerClientId) continue;
                if (!acknowledgements.TryGetValue(id, out var ready) || !ready.Equals(selected))
                    throw new InvalidOperationException("모든 참가자에게 선택한 맵과 같은 버전이 필요합니다.");
            }
            return ids;
        }

        private bool IsSupported(RoomSelection value) => value.IsValid &&
            MultiplayerMapCatalog.TryResolve(maps, value.MapId, value.ContentVersion, out _);

        private static SessionProperty ToProperty(RoomSelection value) =>
            new SessionProperty(FormattableString.Invariant($"{value.MapId}/{value.ContentVersion}/{value.Goal}/{value.Revision}"),
                VisibilityPropertyOptions.Member);

        private static RoomSelection ReadSelection(ISession active)
        {
            if (!active.Properties.TryGetValue(SelectionKey, out var property) || property?.Value == null)
                return default;
            var fields = property.Value.Split('/');
            if (fields.Length != 4 || fields[0].Length > 48 || !int.TryParse(fields[1], out var version) ||
                !int.TryParse(fields[2], out var goal) || !int.TryParse(fields[3], out var revision))
                return default;
            return new RoomSelection(fields[0], version, goal, revision);
        }

        private void Subscribe()
        {
            BindSceneHooks();
            session.Changed += SessionChanged;
            session.RemovedFromSession += RoomLost;
            session.Deleted += RoomLost;
            session.SessionHostChanged += HostChanged;
            session.StateChanged += StateChanged;
            network.OnClientConnectedCallback += ConnectionChanged;
            network.OnClientDisconnectCallback += Disconnected;
            network.OnClientStopped += NetworkStopped;
            if (IsHost) network.CustomMessagingManager.RegisterNamedMessageHandler(AcknowledgeMessage, ReceiveAcknowledgement);
        }

        private void SessionChanged()
        {
            if (!IsOpen) return;
            var value = ReadSelection(session);
            if (!IsHost && value.IsValid && value.Revision >= Selection.Revision && !value.Equals(Selection))
            {
                Selection = value;
                SendAcknowledgement();
            }
            Changed?.Invoke();
        }

        private void SendAcknowledgement()
        {
            if (IsHost || !IsSupported(Selection) || network == null || !network.IsConnectedClient) return;
            // Every selection edit increments the revision. Include the full tuple to catch
            // different local content and ambiguous service responses when retrying a write.
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe(new FixedString64Bytes(Selection.MapId));
            writer.WriteValueSafe(Selection.ContentVersion);
            writer.WriteValueSafe(Selection.Goal);
            writer.WriteValueSafe(Selection.Revision);
            network.CustomMessagingManager.SendNamedMessage(AcknowledgeMessage, NetworkManager.ServerClientId, writer);
        }

        private void ReceiveAcknowledgement(ulong sender, FastBufferReader reader)
        {
            if (!IsHost || !network.ConnectedClients.ContainsKey(sender)) return;
            try
            {
                reader.ReadValueSafe(out FixedString64Bytes map);
                reader.ReadValueSafe(out int version);
                reader.ReadValueSafe(out int goal);
                reader.ReadValueSafe(out int revision);
                var value = new RoomSelection(map.ToString(), version, goal, revision);
                if (!value.IsValid || reader.Position != reader.Length) return;
                acknowledgements[sender] = value;
                Changed?.Invoke();
            }
            catch (OverflowException) { /* Ignore a truncated message. */ }
        }

        private void ConnectionChanged(ulong id) => Changed?.Invoke();
        private void Disconnected(ulong id)
        {
            acknowledgements.Remove(id);
            if (!originalHost && (network == null || !network.IsConnectedClient || id == network.LocalClientId))
                RoomLost();
            else Changed?.Invoke();
        }

        private void HostChanged(string _) => RoomLost();
        private void NetworkStopped(bool _) => RoomLost();
        private void StateChanged(SessionState state)
        {
            if (state == SessionState.Disconnected || state == SessionState.Deleted) RoomLost();
        }
        private void RoomLost()
        {
            if (!IsOpen) return;
            if (MultiplayerRoomServices.ActiveRound.HasValue)
                MultiplayerRoomServices.ReturnNotice = "방 연결이 종료되어 경기를 마쳤습니다. 새 방을 만들거나 코드로 참가하세요.";
            closing = CloseAsync();
        }

        private async Task RecoverSessionStateAsync()
        {
            var active = session;
            if (active == null) return;
            try
            {
                await active.RefreshAsync();
                EnsureCurrent(active);
                Selection = ReadSelection(active);
            }
            catch { await CloseAsync(); }
        }

        private void RequireHost()
        {
            if (!IsHost) throw new InvalidOperationException("방장만 이 설정을 변경할 수 있습니다.");
        }

        private void EnsureCurrent(ISession expected)
        {
            ThrowIfDisposed();
            if (session != expected) throw new InvalidOperationException("방 연결이 종료되었습니다.");
        }

        private void ThrowIfDisposed()
        {
            if (disposed) throw new ObjectDisposedException(nameof(RelayRoomConnection));
        }

        private void BeginOperation()
        {
            ThrowIfDisposed();
            if (IsBusy) throw new InvalidOperationException("이전 요청을 처리하고 있습니다.");
            IsBusy = true;
            Changed?.Invoke();
        }

        private void EndOperation()
        {
            IsBusy = false;
            if (disposed) closing = CloseAsync();
            else Changed?.Invoke();
        }

        public async Task LeaveAsync()
        {
            BeginOperation();
            try { await CloseAsync(); }
            finally { EndOperation(); }
        }

        private async Task CloseAsync()
        {
            var previous = session;
            var manager = network;
            bool returnToTitle = UnbindSceneHooks();
            session = null;
            network = null;
            Selection = default;
            acknowledgements.Clear();
            if (previous != null)
            {
                previous.Changed -= SessionChanged;
                previous.RemovedFromSession -= RoomLost;
                previous.Deleted -= RoomLost;
                previous.SessionHostChanged -= HostChanged;
                previous.StateChanged -= StateChanged;
            }
            if (manager != null)
            {
                manager.OnClientConnectedCallback -= ConnectionChanged;
                manager.OnClientDisconnectCallback -= Disconnected;
                manager.OnClientStopped -= NetworkStopped;
                if (originalHost) manager.CustomMessagingManager?.UnregisterNamedMessageHandler(AcknowledgeMessage);
            }
            if (!disposed) Changed?.Invoke();
            try
            {
                if (previous != null && previous.State != SessionState.Deleted)
                {
                    if (originalHost && previous.IsHost) await previous.AsHost().DeleteAsync();
                    else await previous.LeaveAsync();
                }
            }
            catch (Exception ex) { Debug.LogWarning($"멀티플레이 방 정리 중 연결이 끊어졌습니다. {ex.Message}"); }
            finally
            {
                if (manager != null)
                {
                    if (manager.IsListening) manager.Shutdown();
                    UnityEngine.Object.Destroy(manager.gameObject);
                }
                if (returnToTitle && !Application.exitCancellationToken.IsCancellationRequested)
                    MultiplayerRoomServices.RequestScene?.Invoke("00_Bootstrap");
            }
        }

        public void Dispose()
        {
            disposed = true;
            Changed = null;
            if (!IsBusy && IsOpen) closing = CloseAsync();
        }
    }
}
