namespace BelgianOidcMock.Tests;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Oidc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

/// <summary>RP-initiated logout: the end-session endpoint redirects only to registered post-logout URIs.</summary>
public sealed class EndSessionTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const string Evil = "https://evil.test/signout-callback-oidc";

    private readonly HttpClient mock = factory.CreateMockClient();

    [Fact]
    public async Task Discovery_names_the_end_session_endpoint()
    {
        JsonNode discovery = JsonNode.Parse(await mock.GetStringAsync(EndpointPaths.Discovery))!;

        Assert.Equal(TestValues.Issuer + EndpointPaths.EndSession, discovery[DiscoveryNames.EndSessionEndpoint]!.GetValue<string>());
    }

    [Fact]
    public async Task A_valid_hint_and_registered_uri_redirect_with_the_state()
    {
        HttpResponseMessage response = await EndSessionAsync(await IdTokenAsync(), null, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Uri location = response.Headers.Location!;
        Assert.Equal(TestValues.PostLogoutRedirectUri, location.GetLeftPart(UriPartial.Path));
        Assert.Equal(TestValues.State, QueryHelpers.ParseQuery(location.Query)[OidcParameterNames.State].ToString());
    }

    [Fact]
    public async Task Without_state_the_uri_is_returned_as_registered()
    {
        HttpResponseMessage response = await EndSessionAsync(await IdTokenAsync(), null, TestValues.PostLogoutRedirectUri, null);

        Assert.Equal(new Uri(TestValues.PostLogoutRedirectUri), response.Headers.Location);
    }

    [Theory]
    [InlineData(Evil)]
    [InlineData(TestValues.RedirectUri)]
    [InlineData("https://app.test/signout-callback-oidc?next=https://evil.test")]
    public async Task An_unregistered_uri_shows_the_signed_out_page_without_redirect_or_state(string uri)
    {
        HttpResponseMessage response = await EndSessionAsync(await IdTokenAsync(), null, uri, TestValues.State);
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Contains(Messages.SignedOutTitle, body, StringComparison.Ordinal);
        Assert.DoesNotContain(TestValues.State, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_client_id_that_differs_from_the_hint_is_refused()
    {
        HttpResponseMessage response = await EndSessionAsync(
            await IdTokenAsync(), TestValues.PublicClientId, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Without_a_hint_the_client_id_identifies_the_client()
    {
        HttpResponseMessage response = await EndSessionAsync(null, TestValues.ClientId, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task Without_a_hint_or_client_id_there_is_no_redirect()
    {
        HttpResponseMessage response = await EndSessionAsync(null, null, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task An_expired_hint_is_accepted()
    {
        string expired = Sign(
            factory.Services.GetRequiredService<SigningKeys>().Credentials,
            TestValues.Issuer,
            DateTimeOffset.UtcNow.AddDays(-2));

        HttpResponseMessage response = await EndSessionAsync(expired, null, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task A_hint_signed_elsewhere_identifies_no_one_even_with_a_client_id()
    {
        using RSA other = RSA.Create(2048);
        string forged = Sign(new SigningCredentials(new RsaSecurityKey(other), SecurityAlgorithms.RsaSha256), TestValues.Issuer, DateTimeOffset.UtcNow);

        HttpResponseMessage response = await EndSessionAsync(forged, TestValues.ClientId, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_hint_from_another_issuer_identifies_no_one()
    {
        string foreign = Sign(factory.Services.GetRequiredService<SigningKeys>().Credentials, "https://other.test", DateTimeOffset.UtcNow);

        HttpResponseMessage response = await EndSessionAsync(foreign, null, TestValues.PostLogoutRedirectUri, TestValues.State);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_client_without_post_logout_uris_is_never_redirected()
    {
        HttpResponseMessage response = await EndSessionAsync(null, TestValues.PublicClientId, TestValues.PublicRedirectUri, TestValues.State);

        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task A_form_post_works_like_a_get()
    {
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.IdTokenHint] = await IdTokenAsync(),
            [OidcParameterNames.PostLogoutRedirectUri] = TestValues.PostLogoutRedirectUri,
            [OidcParameterNames.State] = TestValues.State,
        };

        HttpResponseMessage response = await mock.PostAsync(EndpointPaths.EndSession, new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static string Sign(SigningCredentials credentials, string issuer, DateTimeOffset issuedAt) =>
        new JsonWebTokenHandler().CreateToken(
            new JsonObject
            {
                [ClaimNames.Issuer] = issuer,
                [ClaimNames.Subject] = "someone",
                [ClaimNames.Audience] = TestValues.ClientId,
                [ClaimNames.IssuedAt] = issuedAt.ToUnixTimeSeconds(),
                [ClaimNames.Expires] = issuedAt.AddHours(1).ToUnixTimeSeconds(),
            }.ToJsonString(),
            credentials,
            new Dictionary<string, object> { [JwtHeaderParameterNames.Typ] = JwtConstants.HeaderType });

    private async Task<string> IdTokenAsync()
    {
        string code = await Rp.CodeAsync(mock, new Dictionary<string, string?> { [OidcParameterNames.LoginHint] = "p01" });
        HttpResponseMessage response = await Rp.RedeemAsync(mock, code);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())![OidcParameterNames.IdToken]!.GetValue<string>();
    }

    private Task<HttpResponseMessage> EndSessionAsync(string? hint, string? clientId, string? uri, string? state)
    {
        Dictionary<string, string?> values = new()
        {
            [OidcParameterNames.IdTokenHint] = hint,
            [OidcParameterNames.ClientId] = clientId,
            [OidcParameterNames.PostLogoutRedirectUri] = uri,
            [OidcParameterNames.State] = state,
        };
        return mock.GetAsync(QueryHelpers.AddQueryString(EndpointPaths.EndSession, values.Where(pair => pair.Value is not null)));
    }
}
