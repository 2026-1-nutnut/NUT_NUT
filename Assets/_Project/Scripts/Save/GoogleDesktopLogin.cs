using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

internal sealed class GoogleDesktopLogin
{
    [Serializable] private class Configuration { public Client installed; }
    [Serializable] private class Client { public string client_id, client_secret; }
    [Serializable] private class Token { public string access_token, refresh_token; public int expires_in; }
    internal static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private readonly Client client;
    internal string RefreshToken { get; private set; }
    private string access;
    private DateTime expires;

    internal GoogleDesktopLogin(string refresh = null)
    {
        var path = Environment.GetEnvironmentVariable("NUTNUT_GOOGLE_DESKTOP_JSON");
        if (string.IsNullOrWhiteSpace(path)) path = Path.Combine(Application.streamingAssetsPath, "NutNutGoogleDesktop.json");
        if (!File.Exists(path)) throw new InvalidOperationException("Google 로그인 설정 파일이 아직 없습니다.");
        client = JsonUtility.FromJson<Configuration>(File.ReadAllText(path))?.installed;
        if (client == null || string.IsNullOrWhiteSpace(client.client_id))
            throw new InvalidOperationException("데스크톱 OAuth 클라이언트 JSON을 확인하세요.");
        RefreshToken = refresh;
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
    private static string RandomValue()
    {
        var bytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Base64Url(bytes);
    }

    internal async Task SignIn(CancellationToken cancel)
    {
        string state = RandomValue(), verifier = RandomValue();
        using var hash = SHA256.Create();
        string challenge = Base64Url(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var stop = timeout.Token.Register(listener.Stop);
        string redirect = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/";
        try
        {
            Application.OpenURL("https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline" +
                "&prompt=select_account%20consent&scope=https%3A%2F%2Fwww.googleapis.com%2Fauth%2Fdrive.appdata" +
                "&client_id=" + Uri.EscapeDataString(client.client_id) + "&redirect_uri=" + Uri.EscapeDataString(redirect) +
                "&code_challenge_method=S256&code_challenge=" + challenge + "&state=" + state);
            while (true)
            {
                using var peer = await listener.AcceptTcpClientAsync();
                using var stream = peer.GetStream();
                using var close = timeout.Token.Register(peer.Close);
                var buffer = new byte[8192];
                int used = 0;
                while (used < buffer.Length)
                {
                    int n = await stream.ReadAsync(buffer, used, buffer.Length - used, timeout.Token);
                    if (n == 0) break;
                    used += n;
                    if (Encoding.ASCII.GetString(buffer, 0, used).Contains("\r\n\r\n")) break;
                }
                var line = Encoding.ASCII.GetString(buffer, 0, used).Split('\r')[0].Split(' ');
                var query = new Dictionary<string,string>();
                if (line.Length == 3 && line[0] == "GET" && line[1].StartsWith("/?", StringComparison.Ordinal))
                    foreach (var pair in line[1].Substring(2).Split('&'))
                    {
                        int equal = pair.IndexOf('=');
                        if (equal > 0) query[pair.Substring(0,equal)] = WebUtility.UrlDecode(pair.Substring(equal+1));
                    }
                bool valid = query.TryGetValue("state", out var returned) && returned == state;
                bool accepted = valid && query.TryGetValue("code", out _) && !query.ContainsKey("error");
                var reply = Encoding.ASCII.GetBytes("HTTP/1.1 " + (accepted ? "200 OK" : "400 Bad Request") +
                    "\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n" +
                    (accepted ? "Return to NutNut to continue." : "Google sign-in was not completed."));
                await stream.WriteAsync(reply, 0, reply.Length, timeout.Token);
                if (!valid) continue;
                if (!accepted) throw new InvalidOperationException("Google 로그인이 취소되었습니다.");
                await Exchange(new Dictionary<string,string> { ["grant_type"]="authorization_code", ["code"]=query["code"],
                    ["redirect_uri"]=redirect, ["code_verifier"]=verifier }, cancel);
                return;
            }
        }
        catch (Exception) when (timeout.IsCancellationRequested) { throw new OperationCanceledException(); }
        finally { listener.Stop(); }
    }

    internal async Task<string> AccessToken(CancellationToken cancel)
    {
        if (access != null && expires > DateTime.UtcNow.AddMinutes(1)) return access;
        if (string.IsNullOrEmpty(RefreshToken)) throw new InvalidOperationException("Google에 다시 로그인하세요.");
        await Exchange(new Dictionary<string,string> { ["grant_type"]="refresh_token", ["refresh_token"]=RefreshToken }, cancel);
        return access;
    }

    private async Task Exchange(Dictionary<string,string> fields, CancellationToken cancel)
    {
        fields["client_id"] = client.client_id;
        if (!string.IsNullOrEmpty(client.client_secret)) fields["client_secret"] = client.client_secret;
        using var form = new FormUrlEncodedContent(fields);
        using var response = await Http.PostAsync(TokenUrl, form, cancel);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Google 인증에 실패했습니다. 다시 로그인하세요.");
        var token = JsonUtility.FromJson<Token>(await response.Content.ReadAsStringAsync());
        if (string.IsNullOrEmpty(token?.access_token)) throw new InvalidDataException("Google 인증 응답 오류");
        access = token.access_token;
        expires = DateTime.UtcNow.AddSeconds(token.expires_in);
        if (!string.IsNullOrEmpty(token.refresh_token)) RefreshToken = token.refresh_token;
    }
}
