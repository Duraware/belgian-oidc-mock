namespace BelgianOidcMock.Oidc;

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Oidc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

/// <summary>
/// Makes the ID token and the access token. Both are signed JWTs; the access token carries the person's
/// claims as well, so <c>/userinfo</c> needs no server-side state. Claims are copied as they are, so a broken
/// test person yields a broken token.
/// </summary>
internal sealed class TokenFactory(SigningKeys keys, IOptions<MockOptions> options, TimeProvider time)
{
    private const int TokenIdBytes = 16;

    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    private readonly JsonWebTokenHandler handler = new();

    public TokenSet Issue(string issuer, AuthorizationGrant grant)
    {
        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset expires = now.AddMinutes(options.Value.TokenLifetimeMinutes);
        string method = grant.Method.ToValue();

        JsonObject idToken = new()
        {
            [ClaimNames.Issuer] = issuer,
            [ClaimNames.Subject] = grant.Claims[ClaimNames.Subject]?.DeepClone(),
            [ClaimNames.Audience] = grant.ClientId,
            [ClaimNames.Expires] = expires.ToUnixTimeSeconds(),
            [ClaimNames.IssuedAt] = now.ToUnixTimeSeconds(),
            [ClaimNames.AuthTime] = grant.AuthTime.ToUnixTimeSeconds(),
            [ClaimNames.AuthenticationContext] = method,
        };
        if (grant.Nonce is not null)
        {
            idToken[ClaimNames.Nonce] = grant.Nonce;
        }

        JsonObject accessToken = new()
        {
            [ClaimNames.Issuer] = issuer,
            [ClaimNames.Subject] = grant.Claims[ClaimNames.Subject]?.DeepClone(),
            [ClaimNames.Audience] = grant.ClientId,
            [ClaimNames.ClientId] = grant.ClientId,
            [ClaimNames.Scope] = grant.Scope,
            [ClaimNames.Expires] = expires.ToUnixTimeSeconds(),
            [ClaimNames.IssuedAt] = now.ToUnixTimeSeconds(),
            [ClaimNames.TokenId] = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenIdBytes)),
            [ClaimNames.AuthenticationContext] = method,
        };

        if (Scopes.Has(grant.Scope, ScopeNames.Profile))
        {
            CopyProfile(grant.Claims, idToken);
            CopyProfile(grant.Claims, accessToken);
        }

        return new TokenSet(
            Sign(idToken, JwtConstants.HeaderType),
            Sign(accessToken, ProtocolValues.AccessTokenType),
            (int)(expires - now).TotalSeconds);
    }

    /// <summary>The access token's payload when it is valid and was issued here, otherwise <c>null</c>.</summary>
    public async Task<JsonObject?> ReadAccessTokenAsync(string issuer, string token)
    {
        TokenValidationResult result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidateAudience = false,
            IssuerSigningKey = keys.Key,
            ValidTypes = [ProtocolValues.AccessTokenType],
            ClockSkew = ClockSkew,
        });

        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
        {
            return null;
        }

        return JsonNode.Parse(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(jwt.EncodedPayload))) as JsonObject;
    }

    /// <summary>
    /// The audience of an ID token issued here, used as <c>id_token_hint</c>; <c>null</c> when the token was not
    /// issued here or is malformed. An expired token is accepted: a sign-out often comes after the token expired.
    /// </summary>
    public async Task<string?> ReadIdTokenHintAudienceAsync(string issuer, string token)
    {
        TokenValidationResult result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidateAudience = false,
            ValidateLifetime = false,
            IssuerSigningKey = keys.Key,
            ValidTypes = [JwtConstants.HeaderType],
        });

        return result.IsValid && result.SecurityToken is JsonWebToken jwt && jwt.Audiences.Count() == 1
            ? jwt.Audiences.Single()
            : null;
    }

    private string Sign(JsonObject payload, string type) =>
        handler.CreateToken(
            payload.ToJsonString(),
            keys.Credentials,
            new Dictionary<string, object> { [JwtHeaderParameterNames.Typ] = type });

    private static void CopyProfile(JsonObject from, JsonObject to)
    {
        foreach (string claim in ClaimNames.Profile)
        {
            if (from.TryGetPropertyValue(claim, out JsonNode? value))
            {
                to[claim] = value?.DeepClone();
            }
        }
    }
}
