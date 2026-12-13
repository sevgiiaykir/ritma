using System.Net.Http.Json;
using System.Text.Json;

namespace Ritma.Api.Tests;

public static class TestClient
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Çerezli istemci. Çerez süreleri sunucunun sahte saatine göre değerlendirilir (bkz. <see cref="FakeClockCookieHandler"/>);
    /// yönlendirme izlenmez (yerleşik çerez ve yönlendirme işleyicileri eklenmez).
    /// </summary>
    public static HttpClient NewClient(this RitmaFactory factory) =>
        factory.CreateDefaultClient(new FakeClockCookieHandler(factory.Clock));

    /// <summary>Yeni bir sağlayıcı kaydeder; çerezli istemciyi döndürür.</summary>
    public static async Task<HttpClient> RegisterAsync(
        this RitmaFactory factory, string email = "a@test.tr", string name = "Ayşe Yılmaz", string password = "parola123")
    {
        var client = factory.NewClient();
        var response = await client.PostJsonAsync("/api/auth/register", new { email, password, displayName = name });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return client;
    }

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string path, object? body = null) =>
        client.PostAsJsonAsync(path, body ?? new { }, Json);

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string path, object body) =>
        client.PutAsJsonAsync(path, body, Json);

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Json);
}
