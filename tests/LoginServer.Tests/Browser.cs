using System.Net;
using System.Text.RegularExpressions;

namespace LoginServer.Tests;

/// <summary>A minimal browser: keeps cookies and submits forms along with their hidden fields.</summary>
public partial class Browser(HttpClient http)
{
    public HttpClient Http => http;

    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);

    public async Task<HttpResponseMessage> SubmitAsync(string page, Dictionary<string, string> fields, string? action = null)
    {
        var response = await http.GetAsync(page);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var form = new Dictionary<string, string>();
        foreach (var tag in HiddenInput().Matches(html).Select(match => match.Value))
        {
            form[Attribute(tag, "name")] = Attribute(tag, "value");
        }

        foreach (var (name, value) in fields)
        {
            form[name] = value;
        }

        return await http.PostAsync(action ?? page, new FormUrlEncodedContent(form));
    }

    public Task<HttpResponseMessage> SignInAsync(
        string email, string password = LoginServerFactory.Password, string page = "/account/login") =>
        SubmitAsync(page, new() { ["Email"] = email, ["Password"] = password });

    public async Task<bool> IsSignedInAsync() =>
        (await http.GetAsync("/account/profile")).StatusCode == HttpStatusCode.OK;

    private static string Attribute(string tag, string name) =>
        WebUtility.HtmlDecode(Regex.Match(tag, $"\\b{name}=\"([^\"]*)\"").Groups[1].Value);

    [GeneratedRegex("<input[^>]*type=\"hidden\"[^>]*>")]
    private static partial Regex HiddenInput();
}

public static class ResponseAssertions
{
    public static void RedirectsTo(this HttpResponseMessage response, string path)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        Assert.True(location.StartsWith(path, StringComparison.Ordinal), $"Expected a redirect to {path}, got {location}");
    }

    public static async Task ShowsAsync(this HttpResponseMessage response, string text)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(text, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
    }
}
