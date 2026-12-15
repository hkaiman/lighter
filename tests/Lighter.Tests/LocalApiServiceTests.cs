using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class LocalApiServiceTests
{
    private sealed class FakeBackend
    {
        public List<(string? Display, int Value)> Sets { get; } = new();
        public List<string> Profiles { get; } = new();
        public List<bool> Blackouts { get; } = new();

        public LocalApiBackend Create() => new()
        {
            GetStatusJson = () => "{\"globalPercent\":70}",
            GetDisplaysJson = () => "[{\"number\":1,\"percent\":70}]",
            SetBrightness = (display, value) =>
            {
                Sets.Add((display, value));
                return new ApiCommandResult(200, "{\"ok\":true}");
            },
            ApplyProfile = name =>
            {
                Profiles.Add(name);
                return new ApiCommandResult(200, "{\"ok\":true}");
            },
            SetBlackout = enabled =>
            {
                Blackouts.Add(enabled);
                return new ApiCommandResult(200, "{\"ok\":true}");
            }
        };
    }

    [Fact]
    public async Task BindsLoopbackRequiresTokenAndValidatesCommands()
    {
        var backend = new FakeBackend();
        using var service = new LocalApiService(0, "secret-token", backend.Create());
        Assert.True(service.Start());
        Assert.Equal(IPAddress.Loopback, service.BoundAddress);
        Assert.True(service.Port > 0);

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var baseUri = $"http://127.0.0.1:{service.Port}";

        var unauthorized = await client.GetAsync(baseUri + "/v1/status");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, baseUri + "/v1/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "secret-token");
        var status = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.Contains("globalPercent", await status.Content.ReadAsStringAsync());

        var displays = await SendAuthorizedAsync(client, HttpMethod.Get, baseUri + "/v1/displays", null);
        Assert.Equal(HttpStatusCode.OK, displays.StatusCode);
        Assert.Contains("number", await displays.Content.ReadAsStringAsync());

        var invalid = await SendAuthorizedAsync(client, HttpMethod.Post, baseUri + "/v1/set", "{\"value\":200}");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Empty(backend.Sets);

        var invalidJson = await SendAuthorizedAsync(client, HttpMethod.Post, baseUri + "/v1/set", "not json");
        Assert.Equal(HttpStatusCode.BadRequest, invalidJson.StatusCode);
        Assert.Empty(backend.Sets);

        var valid = await SendAuthorizedAsync(client, HttpMethod.Post, baseUri + "/v1/set", "{\"display\":2,\"value\":55}");
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        Assert.Equal(("2", 55), backend.Sets.Single());

        var profile = await SendAuthorizedAsync(client, HttpMethod.Post, baseUri + "/v1/profile", "{\"name\":\"Night\"}");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal("Night", backend.Profiles.Single());

        var blackout = await SendAuthorizedAsync(client, HttpMethod.Post, baseUri + "/v1/blackout", "{\"enabled\":true}");
        Assert.Equal(HttpStatusCode.OK, blackout.StatusCode);
        Assert.True(backend.Blackouts.Single());

        var missing = await SendAuthorizedAsync(client, HttpMethod.Get, baseUri + "/v1/unknown", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpClient client,
        HttpMethod method,
        string uri,
        string? body)
    {
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "secret-token");
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }
}
