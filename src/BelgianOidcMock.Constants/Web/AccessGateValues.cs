namespace BelgianOidcMock.Constants.Web;

/// <summary>Names and limits of the optional access gate (<c>Mock:AccessPassword</c>).</summary>
public static class AccessGateValues
{
    public const string CookieName = "mock_access";
    public const string PasswordField = "password";
    public const string ReturnUrlField = "return_url";
    public const string RateLimitPolicy = "access-gate";

    /// <summary>Password attempts allowed per client address per window.</summary>
    public const int AttemptsPerWindow = 10;
    public const int WindowSeconds = 60;

    /// <summary>How long a granted access lasts.</summary>
    public const int CookieLifetimeHours = 12;

    /// <summary>Partition key when the client address is unknown.</summary>
    public const string UnknownClient = "unknown";

    /// <summary>Mixed into the key that signs the access cookie, so the key is used for nothing else.</summary>
    public const string CookieKeyContext = "belgian-oidc-mock access cookie|";

    /// <summary>Signed part of the cookie value: <c>{0}</c> is the expiry in Unix seconds.</summary>
    public const string CookiePayloadFormat = "granted|{0}";
    public const char CookieSeparator = '.';
}
