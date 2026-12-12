using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BelgianOidcMock.Oidc;

/// <summary>The person claims of the OpenID Connect <c>profile</c> scope that the mock returns.</summary>
public static class ProfileClaims
{
    public static readonly IReadOnlyList<string> All = ["name", "given_name", "family_name", "birthdate", "gender"];
}

/// <summary>The RSA key that signs every token, and its public JWK.</summary>
public sealed class SigningKeys
{
    public SigningKeys(IOptions<MockOptions> options, ILogger<SigningKeys> logger)
    {
        var rsa = RSA.Create(2048);
        if (!string.IsNullOrWhiteSpace(options.Value.SigningKeyPem))
        {
            rsa.ImportFromPem(options.Value.SigningKeyPem);
        }
        else
        {
            logger.LogWarning(
                "No Mock:SigningKeyPem is configured, so a new signing key was made. Tokens issued before a restart will not validate.");
        }

        Key = new RsaSecurityKey(rsa);
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(Key);
        Key.KeyId = Base64UrlEncoder.Encode(jwk.ComputeJwkThumbprint());
        Credentials = new SigningCredentials(Key, SecurityAlgorithms.RsaSha256);
        PublicJwk = new JsonObject
        {
            ["kty"] = "RSA",
            ["use"] = "sig",
            ["alg"] = SecurityAlgorithms.RsaSha256,
            ["kid"] = Key.KeyId,
            ["n"] = jwk.N,
            ["e"] = jwk.E,
        };
    }

    public RsaSecurityKey Key { get; }

    public SigningCredentials Credentials { get; }

    public JsonObject PublicJwk { get; }
}

public sealed record TokenSet(string IdToken, string AccessToken, int ExpiresIn);

/// <summary>
/// Makes the ID token and the access token. Both are signed JWTs; the access token carries the person's
/// claims as well, so <c>/userinfo</c> needs no server-side state. Claims are copied as they are, so a broken
/// test person yields a broken token.
/// </summary>
public sealed class TokenFactory(SigningKeys keys, IOptions<MockOptions> options, TimeProvider time)
{
    private const string AccessTokenType = "at+jwt";
    private readonly JsonWebTokenHandler handler = new();

    public TokenSet Issue(string issuer, AuthorizationGrant grant)
    {
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(options.Value.TokenLifetimeMinutes);
        var withProfile = Scopes.Has(grant.Scope, "profile");

        var idToken = new JsonObject
        {
            ["iss"] = issuer,
            ["sub"] = grant.Claims["sub"]?.DeepClone(),
            ["aud"] = grant.ClientId,
            ["exp"] = expires.ToUnixTimeSeconds(),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["auth_time"] = grant.AuthTime.ToUnixTimeSeconds(),
            ["acr"] = grant.Method,
        };
        if (grant.Nonce is not null)
        {
            idToken["nonce"] = grant.Nonce;
        }

        var accessToken = new JsonObject
        {
            ["iss"] = issuer,
            ["sub"] = grant.Claims["sub"]?.DeepClone(),
            ["aud"] = grant.ClientId,
            ["client_id"] = grant.ClientId,
            ["scope"] = grant.Scope,
            ["exp"] = expires.ToUnixTimeSeconds(),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["jti"] = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)),
            ["acr"] = grant.Method,
        };

        if (withProfile)
        {
            CopyProfile(grant.Claims, idToken);
            CopyProfile(grant.Claims, accessToken);
        }

        return new TokenSet(
            Sign(idToken, JwtConstants.HeaderType),
            Sign(accessToken, AccessTokenType),
            (int)(expires - now).TotalSeconds);
    }

    /// <summary>The access token's payload when it is valid and was issued here, otherwise <c>null</c>.</summary>
    public async Task<JsonObject?> ReadAccessTokenAsync(string issuer, string token)
    {
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidateAudience = false,
            IssuerSigningKey = keys.Key,
            ValidTypes = [AccessTokenType],
            ClockSkew = TimeSpan.FromSeconds(30),
        });

        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
        {
            return null;
        }

        return JsonNode.Parse(Encoding.UTF8.GetString(Base64Url.DecodeFromChars(jwt.EncodedPayload))) as JsonObject;
    }

    private string Sign(JsonObject payload, string type) =>
        handler.CreateToken(
            payload.ToJsonString(),
            keys.Credentials,
            new Dictionary<string, object> { [JwtHeaderParameterNames.Typ] = type });

    private static void CopyProfile(JsonObject from, JsonObject to)
    {
        foreach (var claim in ProfileClaims.All)
        {
            if (from.TryGetPropertyValue(claim, out var value))
            {
                to[claim] = value?.DeepClone();
            }
        }
    }
}

internal static class Scopes
{
    public static bool Has(string? scope, string value) =>
        scope is not null && scope.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(value, StringComparer.Ordinal);
}
