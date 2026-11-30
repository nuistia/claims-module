using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ClaimsModule.IntegrationTests.Infrastructure;

internal static class HttpClientExtensions
{
    /// <summary>Signs in as a seeded user (handler, supervisor or manager) and sends its token from now on.</summary>
    public static async Task<HttpClient> SignInAsAsync(this HttpClient client, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/token", new { userName });
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string token = body.RootElement.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
