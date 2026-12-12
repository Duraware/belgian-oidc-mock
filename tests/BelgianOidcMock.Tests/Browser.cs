namespace BelgianOidcMock.Tests;

using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Net.Http.Headers;

/// <summary>
/// Just enough of a browser: follows redirects between the app and the mock, keeps cookies, and
/// submits the mock's form_post page.
/// </summary>
internal sealed partial class Browser(HttpClient app, HttpClient mock)
{
    private const int MaxHops = 10;
    private const string HtmlMediaType = "text/html";

    private static readonly Uri AppBase = new(TestValues.AppBase);

    private readonly CookieContainer cookies = new();

    public async Task<HttpResponseMessage> GetAsync(Uri url) => await FollowAsync(new HttpRequestMessage(HttpMethod.Get, url), 0);

    private async Task<HttpResponseMessage> FollowAsync(HttpRequestMessage request, int hops)
    {
        Assert.True(hops < MaxHops, "Too many redirects.");
        Uri url = request.RequestUri!;
        bool isApp = url.Host == AppBase.Host;
        if (isApp && cookies.GetCookieHeader(url) is { Length: > 0 } header)
        {
            request.Headers.Add(HeaderNames.Cookie, header);
        }

        HttpResponseMessage response = await (isApp ? app : mock).SendAsync(request);
        if (isApp && response.Headers.TryGetValues(HeaderNames.SetCookie, out IEnumerable<string>? setCookies))
        {
            foreach (string setCookie in setCookies)
            {
                cookies.SetCookies(url, setCookie);
            }
        }

        if (response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found)
        {
            return await FollowAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(url, response.Headers.Location!)), hops + 1);
        }

        string body = response.Content.Headers.ContentType?.MediaType == HtmlMediaType
            ? await response.Content.ReadAsStringAsync()
            : string.Empty;
        if (!isApp && FormAction().Match(body) is { Success: true } form)
        {
            Dictionary<string, string> fields = HiddenField()
                .Matches(body)
                .ToDictionary(match => WebUtility.HtmlDecode(match.Groups[1].Value), match => WebUtility.HtmlDecode(match.Groups[2].Value));
            HttpRequestMessage post = new(HttpMethod.Post, WebUtility.HtmlDecode(form.Groups[1].Value))
            {
                Content = new FormUrlEncodedContent(fields),
            };
            return await FollowAsync(post, hops + 1);
        }

        return response;
    }

    [GeneratedRegex("<form method=\"post\" action=\"([^\"]+)\">")]
    private static partial Regex FormAction();

    [GeneratedRegex("<input type=\"hidden\" name=\"([^\"]*)\" value=\"([^\"]*)\"\\s*/?>")]
    private static partial Regex HiddenField();
}
