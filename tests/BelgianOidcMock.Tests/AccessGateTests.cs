namespace BelgianOidcMock.Tests;

using System.Net;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Net.Http.Headers;

/// <summary>The optional access gate (<c>Mock:AccessPassword</c>).</summary>
public sealed class AccessGateTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private static readonly Dictionary<string, string?> HintP01 = new() { [OidcParameterNames.LoginHint] = "p01" };

    [Fact]
    public async Task Without_a_password_there_is_no_gate()
    {
        HttpClient mock = factory.CreateMockClient();

        HttpResponseMessage home = await mock.GetAsync(EndpointPaths.Home);
        HttpResponseMessage signIn = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>()));
        HttpResponseMessage access = await mock.GetAsync(EndpointPaths.Access);

        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.False(home.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.DoesNotContain(Messages.AccessTitle, await signIn.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, access.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await mock.GetAsync(Rp.AuthorizeUrl(HintP01))).StatusCode);
    }

    [Theory]
    [InlineData(EndpointPaths.Home)]
    [InlineData(EndpointPaths.Persons)]
    public async Task With_a_password_the_pages_show_the_password_form(string path)
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpResponseMessage response = await Client(gated).GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(Messages.AccessTitle, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_hint_sign_in_is_gated_and_never_reaches_the_client()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpResponseMessage response = await Client(gated).GetAsync(Rp.AuthorizeUrl(HintP01));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_wrong_password_says_only_that_and_sets_no_cookie()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpResponseMessage response = await SubmitAsync(Client(gated), "wrong", EndpointPaths.Home);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(Messages.AccessWrongPassword, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
    }

    [Fact]
    public async Task The_right_password_resumes_the_authorization_request()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpClient mock = Client(gated);
        string authorize = Rp.AuthorizeUrl(HintP01);

        string page = await (await mock.GetAsync(authorize)).Content.ReadAsStringAsync();
        Assert.Contains(AttributeEncoded(authorize), page, StringComparison.Ordinal);

        HttpResponseMessage granted = await SubmitAsync(mock, TestValues.AccessPassword, authorize);
        Assert.Equal(HttpStatusCode.Redirect, granted.StatusCode);
        Assert.Equal(authorize, granted.Headers.Location!.OriginalString);

        string cookie = granted.Headers.GetValues(HeaderNames.SetCookie).Single();
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TestValues.AccessPassword, cookie, StringComparison.Ordinal);

        Dictionary<string, string> query = Rp.RedirectQuery(await mock.GetAsync(authorize));
        Assert.True(query.ContainsKey(OidcParameterNames.Code));
        Assert.Equal(TestValues.State, query[OidcParameterNames.State]);
    }

    [Fact]
    public async Task A_form_posted_authorization_request_resumes_as_a_get()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.ClientId] = TestValues.ClientId,
            [OidcParameterNames.State] = TestValues.State,
        };

        string page = await (await Client(gated).PostAsync(EndpointPaths.Authorize, new FormUrlEncodedContent(form))).Content.ReadAsStringAsync();

        Assert.Contains(AttributeEncoded(QueryHelpers.AddQueryString(EndpointPaths.Authorize, form!)), page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test/")]
    [InlineData("/\\evil.test/")]
    [InlineData("javascript:alert(1)")]
    public async Task The_return_url_cannot_leave_the_site(string returnUrl)
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpResponseMessage response = await SubmitAsync(Client(gated), TestValues.AccessPassword, returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(EndpointPaths.Home, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_password_in_the_query_string_is_ignored()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        string url = QueryHelpers.AddQueryString(EndpointPaths.Access, AccessGateValues.PasswordField, TestValues.AccessPassword);

        HttpResponseMessage post = await Client(gated).PostAsync(url, new FormUrlEncodedContent([]));
        HttpResponseMessage get = await Client(gated).GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        Assert.False(post.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.False(get.Headers.Contains(HeaderNames.SetCookie));
    }

    [Theory]
    [InlineData("9999999999.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("granted")]
    [InlineData("1.x")]
    public async Task A_forged_cookie_does_not_open_the_gate(string value)
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpRequestMessage request = new(HttpMethod.Get, EndpointPaths.Home);
        request.Headers.Add(HeaderNames.Cookie, AccessGateValues.CookieName + "=" + value);

        HttpResponseMessage response = await Client(gated).SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_cookie_for_another_password_does_not_open_the_gate()
    {
        await using WebApplicationFactory<Program> first = Gated();
        HttpResponseMessage granted = await SubmitAsync(Client(first), TestValues.AccessPassword, EndpointPaths.Home);
        string cookie = granted.Headers.GetValues(HeaderNames.SetCookie).Single().Split(';')[0];

        await using WebApplicationFactory<Program> other = Gated("another-throwaway-password");
        HttpRequestMessage request = new(HttpMethod.Get, EndpointPaths.Home);
        request.Headers.Add(HeaderNames.Cookie, cookie);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Client(other).SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Wrong_passwords_are_rate_limited()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpClient mock = Client(gated);
        for (int attempt = 0; attempt < AccessGateValues.AttemptsPerWindow; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await SubmitAsync(mock, "wrong", EndpointPaths.Home)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SubmitAsync(mock, TestValues.AccessPassword, EndpointPaths.Home)).StatusCode);
    }

    [Fact]
    public async Task Endpoints_for_clients_and_probes_stay_open()
    {
        await using WebApplicationFactory<Program> gated = Gated();
        HttpClient mock = Client(gated);

        Assert.Equal(HttpStatusCode.OK, (await mock.GetAsync(EndpointPaths.Health)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mock.GetAsync(EndpointPaths.Discovery)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mock.GetAsync(EndpointPaths.Jwks)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mock.GetAsync(EndpointPaths.Stylesheet)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await mock.GetAsync(EndpointPaths.EndSession)).StatusCode);

        HttpResponseMessage token = await mock.PostAsync(EndpointPaths.Token, new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, token.StatusCode);
        Assert.Contains(OAuthErrors.UnsupportedGrantType, await token.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        HttpResponseMessage userInfo = await mock.GetAsync(EndpointPaths.UserInfo);
        Assert.Equal(HttpStatusCode.Unauthorized, userInfo.StatusCode);
        Assert.Equal(HttpValues.InvalidTokenChallenge, userInfo.Headers.WwwAuthenticate.ToString());
    }

    /// <summary>How Razor writes a URL into an attribute: only &amp; needs encoding here.</summary>
    private static string AttributeEncoded(string url) => url.Replace("&", "&amp;", StringComparison.Ordinal);

    private static HttpClient Client(WebApplicationFactory<Program> gated) =>
        gated.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri(TestValues.Issuer) });

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient mock, string password, string returnUrl) =>
        mock.PostAsync(EndpointPaths.Access, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [AccessGateValues.PasswordField] = password,
            [AccessGateValues.ReturnUrlField] = returnUrl,
        }));

    private WebApplicationFactory<Program> Gated(string password = TestValues.AccessPassword) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { [TestValues.AccessPasswordSetting] = password })));
}
