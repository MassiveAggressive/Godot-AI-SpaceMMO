#if TOOLS
using System;
using System.Net.Http;
using SpaceMMO.Shared.Net;

namespace SpaceMMO.Client.DevLauncher;

/// <summary>
/// Asks the local account API's development endpoints for a pilot's hangar copies and to put one back (the
/// "Envanter Geçmişi" tab of the screen). Short local calls, made on the editor's thread: the plugin keeps no background
/// threads. A client is made per call and disposed, so nothing outlives the editor's C# reload.
/// </summary>
public static class HangarHistoryClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static string List(string pilot) =>
        Send(HttpMethod.Get, $"/dev/hangar-history?pilot={Uri.EscapeDataString(pilot)}");

    public static string Restore(string pilot, long id) =>
        Send(HttpMethod.Post, $"/dev/hangar-restore?pilot={Uri.EscapeDataString(pilot)}&id={id}");

    private static string Send(HttpMethod method, string path)
    {
        if (!DevProcesses.IsApiPortOpen()) return "Hesap API'si kapalı; önce sunucuları başlat.";
        try
        {
            using var http = new HttpClient { Timeout = Timeout };
            using var request = new HttpRequestMessage(method, NetConfig.DefaultAccountApiUrl.TrimEnd('/') + path);
            using var response = http.Send(request);
            using var reader = new System.IO.StreamReader(response.Content.ReadAsStream());
            var text = reader.ReadToEnd().TrimEnd();
            return response.IsSuccessStatusCode ? text : $"API {(int)response.StatusCode} döndü. {text}";
        }
        catch (Exception e)
        {
            return $"API'ye ulaşılamadı: {e.GetBaseException().Message}";
        }
    }
}
#endif
