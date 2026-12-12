namespace BelgianOidcMock.Oidc;

using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;

/// <summary>
/// Single-use authorization codes, kept in memory. The mock must therefore run as one instance
/// (one replica): a code issued by one instance cannot be redeemed at another.
/// </summary>
internal sealed class AuthorizationCodeStore(TimeProvider time)
{
    private const int CodeBytes = 32;

    private readonly ConcurrentDictionary<string, AuthorizationGrant> grants = new(StringComparer.Ordinal);

    public string Add(AuthorizationGrant grant)
    {
        RemoveExpired();
        string code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CodeBytes));
        grants[code] = grant;
        return code;
    }

    /// <summary>Takes the grant out of the store: a second redeem of the same code fails.</summary>
    public AuthorizationGrant? Redeem(string? code)
    {
        if (string.IsNullOrEmpty(code) || !grants.TryRemove(code, out AuthorizationGrant? grant))
        {
            return null;
        }

        return grant.ExpiresAt > time.GetUtcNow() ? grant : null;
    }

    private void RemoveExpired()
    {
        DateTimeOffset now = time.GetUtcNow();
        foreach (KeyValuePair<string, AuthorizationGrant> entry in grants)
        {
            if (entry.Value.ExpiresAt <= now)
            {
                grants.TryRemove(entry.Key, out _);
            }
        }
    }
}
