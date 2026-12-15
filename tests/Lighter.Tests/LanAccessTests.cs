using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class LanAccessTests
{
    [Fact]
    public void PairingRevocationExpiryAndRateLimit()
    {
        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var service = new LanAccessService(nowUtc: () => now, maxFailures: 3, lockout: TimeSpan.FromMinutes(1));

        service.GeneratePairingCode(TimeSpan.FromMinutes(5), fixedCode: "123456");
        Assert.False(service.TryPair("000000", "Phone").Success);

        var paired = service.TryPair("123456", "Phone");
        Assert.True(paired.Success);
        Assert.NotNull(paired.Token);
        Assert.Single(service.Devices);

        Assert.False(service.TryPair("123456", "Second").Success);
        Assert.True(service.ValidateToken(paired.Token, out var deviceName));
        Assert.Equal("Phone", deviceName);

        Assert.True(service.Revoke(paired.DeviceId!));
        Assert.False(service.ValidateToken(paired.Token, out _));
        Assert.Empty(service.Devices);

        service.GeneratePairingCode(TimeSpan.FromMinutes(5), fixedCode: "222222");
        now = now.AddMinutes(6);
        Assert.False(service.TryPair("222222", "Late").Success);

        var ip = IPAddress.Parse("192.168.1.50");
        service.RecordFailure(ip);
        service.RecordFailure(ip);
        Assert.False(service.IsRateLimited(ip, out _));
        service.RecordFailure(ip);
        Assert.True(service.IsRateLimited(ip, out var retryAfter));
        Assert.True(retryAfter > TimeSpan.Zero);

        now = now.AddMinutes(2);
        Assert.False(service.IsRateLimited(ip, out _));
    }

    [Fact]
    public async Task LanListenerRequiresExplicitPairingAndTls()
    {
        var lan = new LanAccessService();
        laneCode(lan);
        var backend = new LocalApiBackend
        {
            GetStatusJson = () => "{\"globalPercent\":70}",
            GetDisplaysJson = () => "[]",
            SetBrightness = (_, _) => new ApiCommandResult(200, "{\"ok\":true}"),
            ApplyProfile = _ => new ApiCommandResult(200, "{\"ok\":true}"),
            SetBlackout = _ => new ApiCommandResult(200, "{\"ok\":true}")
        };

        using var api = LocalApiService.CreateLan(0, lan, backend, LanCertificateService.Create());
        Assert.True(api.Start());
        Assert.Equal(IPAddress.Any, api.BoundAddress);

        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        var baseUri = $"https://127.0.0.1:{api.Port}";

        var page = await client.GetStringAsync(baseUri + "/");
        Assert.Contains("Lighter remote", page);

        var noToken = await client.GetAsync(baseUri + "/v1/status");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);

        var pairResponse = await client.PostAsync(
            baseUri + "/v1/pair",
            new StringContent("{\"code\":\"654321\",\"deviceName\":\"Test phone\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, pairResponse.StatusCode);
        using var pairJson = JsonDocument.Parse(await pairResponse.Content.ReadAsStringAsync());
        var token = pairJson.RootElement.GetProperty("token").GetString()!;
        var deviceId = pairJson.RootElement.GetProperty("deviceId").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Get, baseUri + "/v1/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var authorized = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);

        Assert.True(lan.Revoke(deviceId));
        using var revokedRequest = new HttpRequestMessage(HttpMethod.Get, baseUri + "/v1/status");
        revokedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var revoked = await client.SendAsync(revokedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public void LanAccessIsOffByDefault()
    {
        var settings = new AppSettings();
        Assert.False(settings.LanEnabled);
    }

    private static void laneCode(LanAccessService lan) => lan.GeneratePairingCode(fixedCode: "654321");
}
