namespace BelgianOidcMock.Oidc;

using System.Globalization;
using System.Text.RegularExpressions;
using BelgianOidcMock.Constants.Mock;
using Microsoft.Extensions.Options;

/// <summary>Looks up configured clients and checks their redirect and post-logout redirect URIs.</summary>
internal sealed class ClientRegistry(IOptions<MockOptions> options)
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    public MockClient? Find(string? clientId) =>
        string.IsNullOrEmpty(clientId)
            ? null
            : options.Value.Clients.FirstOrDefault(client => string.Equals(client.ClientId, clientId, StringComparison.Ordinal));

    public static bool IsRedirectAllowed(MockClient client, string redirectUri) =>
        IsAllowed(client.RedirectUris, redirectUri);

    public static bool IsPostLogoutRedirectAllowed(MockClient client, string redirectUri) =>
        IsAllowed(client.PostLogoutRedirectUris, redirectUri);

    private static bool IsAllowed(List<string> patterns, string redirectUri)
    {
        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length > 0
            || redirectUri.Contains(TextValues.Fragment))
        {
            return false;
        }

        return patterns.Any(pattern => Matches(pattern, redirectUri));
    }

    private static bool Matches(string pattern, string value)
    {
        if (!pattern.Contains(TextValues.RedirectWildcard))
        {
            return string.Equals(pattern, value, StringComparison.Ordinal);
        }

        // The host wildcard first: otherwise each of its two stars would be read as a single wildcard.
        string escaped = Regex.Escape(pattern)
            .Replace(TextValues.EscapedHostWildcard, TextValues.HostWildcardPattern, StringComparison.Ordinal)
            .Replace(TextValues.EscapedRedirectWildcard, TextValues.RedirectWildcardPattern, StringComparison.Ordinal);
        string regex = string.Format(CultureInfo.InvariantCulture, TextValues.WholeValueRegexFormat, escaped);
        return Regex.IsMatch(value, regex, RegexOptions.CultureInvariant, MatchTimeout);
    }
}
