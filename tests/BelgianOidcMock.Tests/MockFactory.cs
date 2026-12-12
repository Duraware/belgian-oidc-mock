using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BelgianOidcMock.Tests;

/// <summary>Hosts the mock in memory, with a fixed issuer and two test clients.</summary>
public sealed class MockFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "https://mock.test";
    public const string ClientId = "test-client";
    public const string ClientSecret = "test-secret";
    public const string RedirectUri = "https://app.test/signin-oidc";
    public const string PublicClientId = "test-public";
    public const string PublicRedirectUri = "http://localhost:4200/callback";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mock:Issuer"] = Issuer,
            ["Mock:ClientsJson"] = $$"""
                [
                  { "clientId": "{{ClientId}}", "clientSecret": "{{ClientSecret}}", "redirectUris": ["{{RedirectUri}}"] },
                  { "clientId": "{{PublicClientId}}", "redirectUris": ["http://localhost:*/callback"] }
                ]
                """,
        }));
    }

    public HttpClient CreateMockClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri(Issuer) });
}

/// <summary>Small helpers that play the part of a relying party.</summary>
internal static class Rp
{
    public static (string Verifier, string Challenge) Pkce()
    {
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return (verifier, Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
    }

    public static string AuthorizeUrl(IDictionary<string, string?> extra, string clientId = MockFactory.ClientId, string redirectUri = MockFactory.RedirectUri)
    {
        var values = new Dictionary<string, string?>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid profile",
            ["state"] = "state-123",
            ["nonce"] = "nonce-456",
        };
        foreach (var (key, value) in extra)
        {
            values[key] = value;
        }

        return QueryHelpers.AddQueryString("/authorize", values.Where(kv => kv.Value is not null));
    }

    public static Dictionary<string, string> RedirectQuery(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        return QueryHelpers.ParseQuery(location.Query).ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
    }

    /// <summary>Signs in through <c>login_hint</c> and returns the authorization code.</summary>
    public static async Task<string> CodeAsync(HttpClient mock, IDictionary<string, string?> extra)
    {
        var query = RedirectQuery(await mock.GetAsync(AuthorizeUrl(extra)));
        Assert.True(query.ContainsKey("code"), $"No code returned: {string.Join(", ", query)}");
        Assert.Equal("state-123", query["state"]);
        Assert.Equal(MockFactory.Issuer, query["iss"]);
        return query["code"];
    }

    public static Task<HttpResponseMessage> RedeemAsync(
        HttpClient mock, string code, string? verifier = null, string clientId = MockFactory.ClientId,
        string? secret = MockFactory.ClientSecret, string redirectUri = MockFactory.RedirectUri)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId,
        };
        if (secret is not null)
        {
            form["client_secret"] = secret;
        }

        if (verifier is not null)
        {
            form["code_verifier"] = verifier;
        }

        return mock.PostAsync("/token", new FormUrlEncodedContent(form));
    }

    /// <summary>Signs in and returns the validated ID token's payload.</summary>
    public static async Task<JsonObject> IdTokenAsync(HttpClient mock, IDictionary<string, string?> extra)
    {
        var code = await CodeAsync(mock, extra);
        var response = await RedeemAsync(mock, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        return await ValidateIdTokenAsync(mock, tokens["id_token"]!.GetValue<string>());
    }

    public static async Task<JsonObject> ValidateIdTokenAsync(HttpClient mock, string idToken)
    {
        var keys = new JsonWebKeySet(await mock.GetStringAsync("/jwks"));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = MockFactory.Issuer,
            ValidAudience = MockFactory.ClientId,
            IssuerSigningKeys = keys.Keys,
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        var jwt = (JsonWebToken)result.SecurityToken;
        return JsonNode.Parse(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(jwt.EncodedPayload)))!.AsObject();
    }

    public static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);
}
