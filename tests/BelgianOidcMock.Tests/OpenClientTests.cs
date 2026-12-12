namespace BelgianOidcMock.Tests;

using System.Net;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Oidc;
using Microsoft.AspNetCore.WebUtilities;

/// <summary>
/// The built-in <c>open-dev</c> client: any HTTPS host may use it without being registered, but only with the
/// ASP.NET Core callback paths, and the host wildcard never reaches past the host.
/// </summary>
public sealed class OpenClientTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private readonly HttpClient mock = factory.CreateMockClient();

    [Theory]
    [InlineData("https://app.example.com/signin-oidc")]
    [InlineData("https://app.tst.example.com:8443/signin-oidc")]
    [InlineData("https://localhost:5001/signin-oidc")]
    [InlineData("http://localhost:5000/signin-oidc")]
    public async Task Any_https_host_signs_in_without_registration(string redirectUri)
    {
        HttpResponseMessage response = await mock.GetAsync(AuthorizeUrl(redirectUri));
        Dictionary<string, string> query = Rp.RedirectQuery(response);

        Assert.Equal(redirectUri, response.Headers.Location!.GetLeftPart(UriPartial.Path));
        HttpResponseMessage token = await Rp.RedeemAsync(
            mock, query[OidcParameterNames.Code], clientId: TestValues.OpenClientId, secret: TestValues.OpenClientSecret, redirectUri: redirectUri);
        Assert.Equal(HttpStatusCode.OK, token.StatusCode);
    }

    [Theory]
    [InlineData("http://app.example.com/signin-oidc")]
    [InlineData("https://app.example.com/callback")]
    [InlineData("https://app.example.com/other/signin-oidc")]
    [InlineData("https://app.example.com/signin-oidc?next=https://evil.test")]
    [InlineData("https://app.example.com@evil.test/signin-oidc")]
    [InlineData("https://app.example.com/signin-oidc#x")]
    [InlineData("https://app.example.com/signout-callback-oidc")]
    public async Task Other_paths_schemes_and_tricks_are_refused_without_redirect(string redirectUri)
    {
        HttpResponseMessage response = await mock.GetAsync(AuthorizeUrl(redirectUri));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_wrong_secret_is_refused()
    {
        string redirectUri = "https://app.example.com/signin-oidc";
        Dictionary<string, string> query = Rp.RedirectQuery(await mock.GetAsync(AuthorizeUrl(redirectUri)));

        HttpResponseMessage token = await Rp.RedeemAsync(
            mock, query[OidcParameterNames.Code], clientId: TestValues.OpenClientId, secret: "wrong", redirectUri: redirectUri);

        Assert.Equal(HttpStatusCode.Unauthorized, token.StatusCode);
    }

    [Theory]
    [InlineData("https://app.example.com/signout-callback-oidc", true)]
    [InlineData("https://app.tst.example.com:8443/signout-callback-oidc", true)]
    [InlineData("https://app.example.com/", false)]
    [InlineData("https://app.example.com/signin-oidc", false)]
    [InlineData("http://app.example.com/signout-callback-oidc", false)]
    public async Task Sign_out_returns_only_to_the_sign_out_callback_path(string uri, bool redirects)
    {
        string url = QueryHelpers.AddQueryString(EndpointPaths.EndSession, new Dictionary<string, string?>
        {
            [OidcParameterNames.ClientId] = TestValues.OpenClientId,
            [OidcParameterNames.PostLogoutRedirectUri] = uri,
        });

        HttpResponseMessage response = await mock.GetAsync(url);

        Assert.Equal(redirects ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(redirects ? new Uri(uri) : null, response.Headers.Location);
    }

    [Theory]
    [InlineData("https://**/cb", "https://a.b.example:1/cb", true)]
    [InlineData("https://**/cb", "https://a.example/x/cb", false)]
    [InlineData("https://**/cb", "https://a.example:1:2/cb", false)]
    [InlineData("https://**/cb", "https://a.example:123456/cb", false)]
    [InlineData("https://**/cb", "https:///cb", false)]
    [InlineData("https://*.example/cb", "https://a.b.example/cb", false)]
    [InlineData("https://*.example/cb", "https://a.example/cb", true)]
    [InlineData("https://app.**/cb", "https://app.evil.test/cb", true)]
    public void Host_wildcard_matches_a_host_and_port_only(string pattern, string uri, bool allowed)
    {
        MockClient client = new() { ClientId = "c", RedirectUris = [pattern] };

        Assert.Equal(allowed, ClientRegistry.IsRedirectAllowed(client, uri));
    }

    private static string AuthorizeUrl(string redirectUri) =>
        Rp.AuthorizeUrl(
            new Dictionary<string, string?> { [OidcParameterNames.LoginHint] = "p01" },
            TestValues.OpenClientId,
            redirectUri);
}
