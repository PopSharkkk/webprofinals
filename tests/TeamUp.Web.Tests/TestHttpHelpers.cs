using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TeamUp.Web.Tests;

internal static partial class TestHttpHelpers
{
    public static HttpClient CreateCookieClient(TeamUpWebApplicationFactory factory, bool allowAutoRedirect = false)
    {
        return factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowAutoRedirect,
            HandleCookies = true,
        });
    }

    public static async Task<string> GetAntiForgeryTokenAsync(HttpClient client, string path)
    {
        HttpResponseMessage response = await client.GetAsync(new Uri(path, UriKind.Relative));
        response.EnsureSuccessStatusCode();
        string html = await response.Content.ReadAsStringAsync();

        Match match = AntiForgeryTokenRegex().Match(html);
        if (!match.Success)
        {
            throw new InvalidOperationException($"Could not find __RequestVerificationToken in GET {path}.");
        }

        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    public static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        string tokenFormPath,
        IEnumerable<KeyValuePair<string, string>> fields)
    {
        string token = await GetAntiForgeryTokenAsync(client, tokenFormPath);
        List<KeyValuePair<string, string>> payload =
        [
            new("__RequestVerificationToken", token),
            .. fields,
        ];

        using FormUrlEncodedContent content = new(payload);
        return await client.PostAsync(new Uri(path, UriKind.Relative), content);
    }

    public static async Task SignInAsSeededUserAsync(HttpClient client, string emailOrUsername, string password = "Password123!")
    {
        HttpResponseMessage response = await PostFormAsync(
            client,
            "/Account/Login",
            "/Account/Login",
            [
                new("EmailOrUsername", emailOrUsername),
                new("Password", password),
            ]);

        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            string body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Expected redirect on login for '{emailOrUsername}', got {(int)response.StatusCode}: {body}");
        }
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex AntiForgeryTokenRegex();
}
