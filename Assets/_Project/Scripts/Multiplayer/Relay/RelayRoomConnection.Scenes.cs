using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine.SceneManagement;

namespace NutNut.Multiplayer
{
    internal sealed partial class RelayRoomConnection
    {
        private const string TitleScene = "00_Bootstrap";
        private HashSet<ulong> frozenConnections;
        private TaskCompletionSource<bool> transition;
        private string requestedPath;
        private bool issuedLoad;
        private bool sceneHooksBound;

        private void BindSceneHooks()
        {
            network.SceneManager.VerifySceneBeforeLoading = AcceptScene;
            network.SceneManager.OnLoadEventCompleted += LoadFinished;
            MultiplayerRoomServices.BeginNetworkLoad = BeginNetworkLoad;
            MultiplayerRoomServices.ReturnToLobby = ReturnToLobbyAsync;
            sceneHooksBound = true;
        }

        private bool UnbindSceneHooks()
        {
            if (!sceneHooksBound) return false;
            sceneHooksBound = false;
            if (network != null && network.SceneManager != null)
            {
                network.SceneManager.VerifySceneBeforeLoading = null;
                network.SceneManager.OnLoadEventCompleted -= LoadFinished;
            }
            MultiplayerRoomServices.BeginNetworkLoad = null;
            MultiplayerRoomServices.ReturnToLobby = null;
            bool wasInRound = MultiplayerRoomServices.ActiveRound.HasValue || issuedLoad;
            if (MultiplayerRoomServices.PendingRoom == this) MultiplayerRoomServices.PendingRoom = null;
            MultiplayerRoomServices.ActiveRound = null;
            transition?.TrySetException(new InvalidOperationException("씬 전환 중 방 연결이 종료되었습니다."));
            return wasInRound;
        }

        // NGO supplies a build index/name when deciding whether to accept an incoming scene.
        // Require a single unambiguous enabled scene, including on clients before any map Awake.
        private bool AcceptScene(int sceneIndex, string sceneName, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !IsOpen) return false;
            var path = UniqueBuildPath(sceneName);
            if (path == null || (sceneIndex >= 0 && SceneUtility.GetScenePathByBuildIndex(sceneIndex) != path))
                return false;
            if (Path.GetFileNameWithoutExtension(path) == TitleScene)
            {
                MultiplayerRoomServices.ActiveRound = null;
                return true;
            }
            if (!MultiplayerMapCatalog.TryResolve(maps, Selection.MapId, Selection.ContentVersion, out var map) ||
                !string.Equals(path, map.ScenePath, StringComparison.Ordinal)) return false;
            MultiplayerRoomServices.ActiveRound = Selection;
            MultiplayerRoomServices.PendingRoom = this;
            return true;
        }

        private static string UniqueBuildPath(string sceneName)
        {
            string match = null;
            string name = Path.GetFileNameWithoutExtension(sceneName);
            for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(index);
                if (!string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.Ordinal)) continue;
                if (match != null) return null;
                match = path;
            }
            return match;
        }

        private async Task StartRoundAsync(RoomSelection selected)
        {
            RequireHost();
            if (!IsLocked || !Selection.Equals(selected) || frozenConnections == null ||
                !frozenConnections.SetEquals(ReadyRoster(selected)) ||
                !MultiplayerMapCatalog.TryResolve(maps, selected.MapId, selected.ContentVersion, out var map))
                throw new InvalidOperationException("맵 또는 참가자 설정이 바뀌었습니다.");
            MultiplayerRoomServices.PendingRoom = this;
            MultiplayerRoomServices.ActiveRound = selected;
            try
            {
                await TransitionAsync(map.ScenePath);
                MultiplayerRoomServices.RoundLoaded?.Invoke(this, selected);
            }
            catch
            {
                if (IsOpen && SceneManager.GetActiveScene().path == map.ScenePath) await CloseAsync();
                MultiplayerRoomServices.ActiveRound = null;
                if (MultiplayerRoomServices.PendingRoom == this) MultiplayerRoomServices.PendingRoom = null;
                throw;
            }
        }

        private async Task ReturnToLobbyAsync()
        {
            RequireHost();
            if (!MultiplayerRoomServices.ActiveRound.HasValue)
                throw new InvalidOperationException("진행 중인 라운드가 없습니다.");
            frozenConnections = new HashSet<ulong>(network.ConnectedClientsIds);
            await TransitionAsync(TitleScene);
            await UnlockAsync();
        }

        private async Task TransitionAsync(string path)
        {
            if (transition != null) throw new InvalidOperationException("이미 씬을 전환하고 있습니다.");
            requestedPath = path;
            issuedLoad = false;
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            transition = done;
            try
            {
                if (MultiplayerRoomServices.RequestScene?.Invoke(path) != true || !issuedLoad)
                    throw new InvalidOperationException("게임 씬 전환 요청을 시작하지 못했습니다.");
                if (await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(50))) != done.Task)
                    throw new TimeoutException("일부 참가자가 맵 로드를 완료하지 못했습니다.");
                await done.Task;
            }
            catch
            {
                // Once NGO accepts the load, peers can be in different scenes. Close the room
                // instead of reopening its lobby while a slow client is still loading the raid.
                if (issuedLoad && IsOpen) await CloseAsync();
                throw;
            }
            finally
            {
                transition = null;
                requestedPath = null;
                issuedLoad = false;
            }
        }

        // Invoked only by the project SceneLoader in response to GameManager.
        private void BeginNetworkLoad(string path)
        {
            var approvedPath = UniqueBuildPath(requestedPath ?? string.Empty);
            if (!IsHost || transition == null || approvedPath == null || approvedPath != UniqueBuildPath(path))
                throw new InvalidOperationException("승인되지 않은 씬 전환입니다.");
            var status = network.SceneManager.LoadScene(path, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                throw new InvalidOperationException($"네트워크 씬을 시작할 수 없습니다. {status}");
            issuedLoad = true;
        }

        private void LoadFinished(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (transition == null || mode != LoadSceneMode.Single ||
                UniqueBuildPath(sceneName) != UniqueBuildPath(requestedPath)) return;
            if (timedOut.Count == 0 && frozenConnections.SetEquals(completed) &&
                frozenConnections.SetEquals(network.ConnectedClientsIds))
                transition.TrySetResult(true);
            else
                transition.TrySetException(new InvalidOperationException("모든 참가자가 같은 맵에 도착하지 못했습니다."));
        }
    }
}
