namespace BelgianOidcMock.Constants.Web;

/// <summary>Header values, content types and authorization schemes.</summary>
public static class HttpValues
{
    public const string HtmlContentType = "text/html; charset=utf-8";
    public const string TextContentType = "text/plain; charset=utf-8";
    public const string NoStore = "no-store";
    public const string NoSniff = "nosniff";
    public const string HealthyText = "ok";
    public const string BasicScheme = "Basic ";
    public const string BearerScheme = "Bearer ";
    public const string InvalidTokenChallenge = "Bearer error=\"invalid_token\"";

    /// <summary>The Content-Security-Policy of every page: nothing but the mock's own stylesheet.</summary>
    public const string ContentSecurityPolicy =
        "default-src 'none'; style-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'";

    /// <summary>Added to <see cref="ContentSecurityPolicy"/> to allow one script: <c>{0}</c> is its nonce.</summary>
    public const string ScriptNoncePolicyFormat = "; script-src 'nonce-{0}'";
}
