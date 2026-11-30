using System.Net.Http.Headers;
using Newtonsoft.Json.Linq;

namespace Bang.Web.Auth;

public sealed class OsuApiAuthHandler(IConfiguration config) : DelegatingHandler
{
    private static string? access_token;
    private static DateTimeOffset expires_at;
    private static readonly SemaphoreSlim token_lock = new(1, 1);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var token = await getTokenAsync(ct);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return await base.SendAsync(request, ct);
    }

    private async Task<string> getTokenAsync(CancellationToken ct)
    {
        if (access_token is not null && DateTimeOffset.UtcNow < expires_at)
            return access_token;

        await token_lock.WaitAsync(ct);
        try
        {
            if (access_token is not null && DateTimeOffset.UtcNow < expires_at)
                return access_token;

            using var authClient = new HttpClient();
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = config["OsuApi:ClientId"]!,
                ["client_secret"] = config["OsuApi:ClientSecret"]!,
                ["grant_type"] = "client_credentials",
                ["scope"] = "public"
            });

            using var res = await authClient.PostAsync("https://osu.ppy.sh/oauth/token", content, ct);
            res.EnsureSuccessStatusCode();

            var json = JObject.Parse(await res.Content.ReadAsStringAsync(ct));
            access_token = json["access_token"]!.ToString();
            var expiresIn = json["expires_in"]?.Value<int>() ?? 86400;
            expires_at = DateTimeOffset.UtcNow.AddSeconds(expiresIn - 60);

            return access_token;
        }
        finally
        {
            token_lock.Release();
        }
    }
}