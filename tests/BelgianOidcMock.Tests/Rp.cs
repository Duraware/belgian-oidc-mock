namespace BelgianOidcMock.Tests;

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

/// <summary>Small helpers that play the part of a relying party.</summary>
internal static class Rp
{
    private const int VerifierBytes = 32;

    public static (string Verifier, string Challenge) Pkce()
    {
        string verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(VerifierBytes));
        return (verifier, Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
    }

    public static string AuthorizeUrl(
        IDictionary<string, string?> extra, string clientId = TestValues.ClientId, string redirectUri = TestValues.RedirectUri)
    {
        Dictionary<string, string?> values = new()
        {
            [OidcParameterNames.ClientId] = clientId,
            [OidcParameterNames.RedirectUri] = redirectUri,
            [OidcParameterNames.ResponseType] = ProtocolValues.ResponseTypeCode,
            [OidcParameterNames.Scope] = TestValues.ScopeOpenIdProfile,
            [OidcParameterNames.State] = TestValues.State,
            [OidcParameterNames.Nonce] = TestValues.Nonce,
        };
        foreach (KeyValuePair<string, string?> pair in extra)
        {
            values[pair.Key] = pair.Value;
        }

        return QueryHelpers.AddQueryString(EndpointPaths.Authorize, values.Where(pair => pair.Value is not null));
    }

    public static Dictionary<string, string> RedirectQuery(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Uri location = response.Headers.Location!;
        return QueryHelpers.ParseQuery(location.Query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
    }

    /// <summary>Signs in through <c>login_hint</c> and returns the authorization code.</summary>
    public static async Task<string> CodeAsync(HttpClient mock, IDictionary<string, string?> extra)
    {
        Dictionary<string, string> query = RedirectQuery(await mock.GetAsync(AuthorizeUrl(extra)));
        Assert.True(query.ContainsKey(OidcParameterNames.Code), $"No code returned: {string.Join(", ", query)}");
        Assert.Equal(TestValues.State, query[OidcParameterNames.State]);
        Assert.Equal(TestValues.Issuer, query[OidcParameterNames.Issuer]);
        return query[OidcParameterNames.Code];
    }

    public static Task<HttpResponseMessage> RedeemAsync(
        HttpClient mock,
        string code,
        string? verifier = null,
        string clientId = TestValues.ClientId,
        string? secret = TestValues.ClientSecret,
        string redirectUri = TestValues.RedirectUri)
    {
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.GrantType] = ProtocolValues.GrantTypeAuthorizationCode,
            [OidcParameterNames.Code] = code,
            [OidcParameterNames.RedirectUri] = redirectUri,
            [OidcParameterNames.ClientId] = clientId,
        };
        if (secret is not null)
        {
            form[OidcParameterNames.ClientSecret] = secret;
        }

        if (verifier is not null)
        {
            form[OidcParameterNames.CodeVerifier] = verifier;
        }

        return mock.PostAsync(EndpointPaths.Token, new FormUrlEncodedContent(form));
    }

    /// <summary>Signs in and returns the validated ID token's payload.</summary>
    public static async Task<JsonObject> IdTokenAsync(HttpClient mock, IDictionary<string, string?> extra)
    {
        string code = await CodeAsync(mock, extra);
        HttpResponseMessage response = await RedeemAsync(mock, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonObject tokens = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        return await ValidateIdTokenAsync(mock, tokens[OidcParameterNames.IdToken]!.GetValue<string>());
    }

    public static async Task<JsonObject> ValidateIdTokenAsync(HttpClient mock, string idToken)
    {
        JsonWebKeySet keys = new(await mock.GetStringAsync(EndpointPaths.Jwks));
        TokenValidationResult result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuer = TestValues.Issuer,
            ValidAudience = TestValues.ClientId,
            IssuerSigningKeys = keys.Keys,
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        JsonWebToken jwt = (JsonWebToken)result.SecurityToken;
        return JsonNode.Parse(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(jwt.EncodedPayload)))!.AsObject();
    }

    public static AuthenticationHeaderValue Bearer(string token) => new(ProtocolValues.TokenTypeBearer, token);
}
