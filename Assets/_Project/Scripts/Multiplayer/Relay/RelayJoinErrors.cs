using System;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;

namespace NutNut.Multiplayer
{
    internal static class RelayJoinErrors
    {
        internal const string Full = "방이 가득 찼습니다. 다른 방 코드를 입력하세요.";
        internal const string Locked = "이미 경기를 시작한 방입니다. 경기가 끝난 뒤 다시 참가하세요.";
        private const string InvalidCode = "참가 코드가 올바르지 않거나 만료됐습니다. 방장에게 현재 코드를 확인하세요.";
        private const string RateLimit = "참가 요청이 너무 많습니다. 잠시 뒤 다시 시도하세요.";
        private const string Network = "멀티플레이 서비스에 연결할 수 없습니다. 인터넷 연결을 확인하고 다시 시도하세요.";
        private const string Failed = "방에 참가하지 못했습니다. 잠시 뒤 다시 시도하세요.";

        internal static string Describe(Exception error, string disconnectReason)
        {
            // Only accept known reasons from the host. Never display arbitrary peer text.
            if (disconnectReason == Locked || disconnectReason == Full) return disconnectReason;
            bool serviceFailure = false;
            for (var cause = error; cause != null; cause = cause.InnerException)
            {
                string message = cause switch
                {
                    LobbyServiceException lobby => lobby.Reason switch
                    {
                        LobbyExceptionReason.InvalidJoinCode or LobbyExceptionReason.LobbyNotFound or
                            LobbyExceptionReason.Gone => InvalidCode,
                        LobbyExceptionReason.LobbyFull => Full,
                        LobbyExceptionReason.LobbyLocked => Locked,
                        LobbyExceptionReason.RateLimited => RateLimit,
                        LobbyExceptionReason.NetworkError or LobbyExceptionReason.RequestTimeOut or
                            LobbyExceptionReason.ServiceUnavailable or LobbyExceptionReason.GatewayTimeout => Network,
                        _ => null
                    },
                    SessionException session => session.Error switch
                    {
                        SessionError.SessionNotFound or SessionError.SessionDeleted or
                            SessionError.InvalidParameter => InvalidCode,
                        SessionError.RateLimitExceeded => RateLimit,
                        SessionError.Unknown => FromSessionDetail(session.Message),
                        _ => null
                    },
                    RequestFailedException request => request.ErrorCode switch
                    {
                        CommonErrorCodes.TransportError or CommonErrorCodes.Timeout or
                            CommonErrorCodes.ServiceUnavailable => Network,
                        CommonErrorCodes.TooManyRequests => RateLimit,
                        _ => null
                    },
                    TimeoutException => Network,
                    _ => null
                };
                if (message != null) return message;
                serviceFailure |= cause is SessionException or RequestFailedException;
            }
            if (error is SessionException { Error: SessionError.NetworkManagerStartFailed or SessionError.NetworkSetupFailed })
                return Network;
            return serviceFailure ? Failed : null;
        }

        private static string FromSessionDetail(string detail)
        {
            // MPS 2.5 converts several Lobby errors to Unknown and discards the typed cause.
            // The remaining service detail uses session terminology (e.g. "session is full").
            var text = detail?.ToLowerInvariant() ?? "";
            if (text.Contains("full")) return Full;
            if (text.Contains("locked")) return Locked;
            if (text.Contains("code") && (text.Contains("invalid") || text.Contains("not valid"))) return InvalidCode;
            if (text.Contains("network") || text.Contains("connect") || text.Contains("timed out") ||
                text.Contains("timeout") || text.Contains("unavailable") || text.Contains("resolve"))
                return Network;
            return null;
        }
    }
}
