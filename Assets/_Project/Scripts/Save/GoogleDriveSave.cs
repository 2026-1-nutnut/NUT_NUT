using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

internal sealed class GoogleDriveSave
{
    [Serializable] private class About { public User user; }
    [Serializable] private class User { public string permissionId; }
    [Serializable] internal class FileInfo { public string id, md5Checksum; }
    [Serializable] private class Listing { public FileInfo[] files; }
    [Serializable] private class Metadata
    {
        public string name;
        public string[] parents = { "appDataFolder" };
        public Properties appProperties = new Properties();
    }
    [Serializable] private class Properties { public string nutnutSlot = "town-checkpoint"; }
    private const string Api = "https://www.googleapis.com/drive/v3/";
    private const string Upload = "https://www.googleapis.com/upload/drive/v3/files";
    private readonly GoogleDesktopLogin login;
    internal GoogleDriveSave(GoogleDesktopLogin login) => this.login = login;

    internal async Task<string> Account(CancellationToken ct)
    {
        var json = await Send(HttpMethod.Get, Api + "about?fields=user(permissionId)", null, ct);
        string id = JsonUtility.FromJson<About>(json)?.user?.permissionId;
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidDataException("Drive 사용자 정보를 확인할 수 없습니다.");
        return id;
    }

    internal Task<FileInfo> Latest(CancellationToken ct) => Find(null, ct);
    private async Task<FileInfo> Find(string name, CancellationToken ct)
    {
        string query = "trashed = false and appProperties has { key='nutnutSlot' and value='town-checkpoint' }";
        if (name != null) query += " and name='" + name + "'";
        var json = await Send(HttpMethod.Get, Api + "files?spaces=appDataFolder&pageSize=1&orderBy=modifiedTime%20desc" +
            "&fields=files(id,md5Checksum)&q=" + Uri.EscapeDataString(query), null, ct);
        var files = JsonUtility.FromJson<Listing>(json)?.files ?? throw new InvalidDataException("Drive 목록 응답 오류");
        if (files.Length == 0) return null;
        if (string.IsNullOrEmpty(files[0].id) || string.IsNullOrEmpty(files[0].md5Checksum))
            throw new InvalidDataException("Drive 체크포인트 정보 오류");
        return files[0];
    }

    internal Task<string> Download(FileInfo file, CancellationToken ct) =>
        Send(HttpMethod.Get, Api + "files/" + Uri.EscapeDataString(file.id) + "?alt=media", null, ct);

    // One file per installation preserves the other device's checkpoint even on simultaneous uploads.
    internal async Task UploadCheckpoint(string device, string json, CancellationToken ct)
    {
        string name = "NutNut-" + device + ".json";
        var file = await Find(name, ct);
        var body = new StringContent(json, Encoding.UTF8, "application/json");
        if (file != null)
        {
            await Send(new HttpMethod("PATCH"), Upload + "/" + Uri.EscapeDataString(file.id) + "?uploadType=media", body, ct);
            return;
        }
        var parts = new MultipartContent("related");
        parts.Add(new StringContent(JsonUtility.ToJson(new Metadata { name = name }), Encoding.UTF8, "application/json"));
        parts.Add(body);
        await Send(HttpMethod.Post, Upload + "?uploadType=multipart", parts, ct);
    }

    private async Task<string> Send(HttpMethod method, string url, HttpContent body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await login.AccessToken(ct));
        using var response = await GoogleDesktopLogin.Http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new IOException("Google Drive 연결 실패 (HTTP " + (int)response.StatusCode + ")");
        return await response.Content.ReadAsStringAsync();
    }
}
