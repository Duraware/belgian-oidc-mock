using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace BelgianOidcMock.Oidc;

/// <summary>What an authorization code stands for until the client redeems it.</summary>
public sealed record AuthorizationGrant(
    string ClientId,
    string RedirectUri,
    string Scope,
    string? Nonce,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string Method,
    string PersonId,
    JsonObject Claims,
    DateTimeOffset AuthTime,
    DateTimeOffset ExpiresAt);

/// <summary>
/// Single-use authorization codes, kept in memory. The mock must therefore run as one instance
/// (one replica): a code issued by one instance cannot be redeemed at another.
/// </summary>
public sealed class AuthorizationCodeStore(TimeProvider time)
{
    private readonly ConcurrentDictionary<string, AuthorizationGrant> grants = new(StringComparer.Ordinal);

    public string Add(AuthorizationGrant grant)
    {
        RemoveExpired();
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        grants[code] = grant;
        return code;
    }

    /// <summary>Takes the grant out of the store: a second redeem of the same code fails.</summary>
    public AuthorizationGrant? Redeem(string? code)
    {
        if (string.IsNullOrEmpty(code) || !grants.TryRemove(code, out var grant))
        {
            return null;
        }

        return grant.ExpiresAt > time.GetUtcNow() ? grant : null;
    }

    private void RemoveExpired()
    {
        var now = time.GetUtcNow();
        foreach (var (code, grant) in grants)
        {
            if (grant.ExpiresAt <= now)
            {
                grants.TryRemove(code, out _);
            }
        }
    }
}
