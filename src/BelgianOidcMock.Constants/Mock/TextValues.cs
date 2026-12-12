namespace BelgianOidcMock.Constants.Mock;

/// <summary>Separators, patterns and formats the mock uses to read and build text.</summary>
public static class TextValues
{
    /// <summary>Shown for a claim that is missing.</summary>
    public const string MissingValue = "—";

    /// <summary>
    /// The text hashed into a subject: method and person key. Changing it changes every subject, which breaks
    /// apps that stored them.
    /// </summary>
    public const string SubjectSourceFormat = "{0}:{1}";

    /// <summary>Joins the fields of a custom person into its key.</summary>
    public const char CustomKeySeparator = '|';

    /// <summary>Between given name and family name in <c>name</c>.</summary>
    public const char NameSeparator = ' ';

    /// <summary>Between claim names in <c>mock_omit</c>.</summary>
    public const char ListSeparator = ',';

    /// <summary>Between values in <c>scope</c> and <c>acr_values</c>.</summary>
    public const char ValueSeparator = ' ';

    /// <summary>Between client id and secret in HTTP Basic credentials.</summary>
    public const char CredentialSeparator = ':';

    /// <summary>Trimmed from the end of the issuer.</summary>
    public const char PathSeparator = '/';

    /// <summary>Redirect URIs must not have a fragment.</summary>
    public const char Fragment = '#';

    /// <summary>The wildcard in a redirect URI pattern.</summary>
    public const char RedirectWildcard = '*';

    /// <summary>The wildcard as <c>Regex.Escape</c> writes it.</summary>
    public const string EscapedRedirectWildcard = "\\*";

    /// <summary>What a wildcard matches: letters, digits and hyphens only (a port or one host label, never "@", "." or "/").</summary>
    public const string RedirectWildcardPattern = "[A-Za-z0-9-]*";

    /// <summary>The host wildcard in a redirect URI pattern: a whole host name, with an optional port.</summary>
    public const string HostWildcard = "**";

    /// <summary>The host wildcard as <c>Regex.Escape</c> writes it.</summary>
    public const string EscapedHostWildcard = "\\*\\*";

    /// <summary>
    /// What a host wildcard matches: letters, digits, hyphens and dots, then optionally a colon and a port. Never "@",
    /// "/", "?" or "#", so it cannot reach into the user info, the path or the query.
    /// </summary>
    public const string HostWildcardPattern = "[A-Za-z0-9.-]+(?::[0-9]{1,5})?";

    /// <summary>Anchors a redirect URI pattern to the whole value: <c>{0}</c> is the escaped pattern.</summary>
    public const string WholeValueRegexFormat = "^{0}$";

    /// <summary>The script on the form_post page that submits the form: <c>{0}</c> is its nonce.</summary>
    public const string FormPostScriptFormat = "<script nonce=\"{0}\">document.forms[0].submit();</script>";
}
