using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace BelgianOidcMock.Oidc;

/// <summary>Looks up configured clients and checks their redirect URIs.</summary>
public sealed class ClientRegistry(IOptions<MockOptions> options)
{
    public MockClient? Find(string? clientId) =>
        string.IsNullOrEmpty(clientId)
            ? null
            : options.Value.Clients.FirstOrDefault(c => string.Equals(c.ClientId, clientId, StringComparison.Ordinal));

    public static bool IsRedirectAllowed(MockClient client, string redirectUri)
    {
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || uri.UserInfo.Length > 0
            || redirectUri.Contains('#'))
        {
            return false;
        }

        return client.RedirectUris.Any(pattern => Matches(pattern, redirectUri));
    }

    private static bool Matches(string pattern, string value)
    {
        if (!pattern.Contains('*'))
        {
            return string.Equals(pattern, value, StringComparison.Ordinal);
        }

        // A wildcard stands for letters, digits and hyphens only: a port or one host label, never "@", "." or "/".
        var regex = "^" + Regex.Escape(pattern).Replace("\\*", "[A-Za-z0-9-]*") + "$";
        return Regex.IsMatch(value, regex, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}
