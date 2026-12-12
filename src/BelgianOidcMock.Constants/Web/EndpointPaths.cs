namespace BelgianOidcMock.Constants.Web;

/// <summary>The mock's URL paths.</summary>
public static class EndpointPaths
{
    public const string Home = "/";
    public const string Discovery = "/.well-known/openid-configuration";
    public const string Jwks = "/jwks";
    public const string Authorize = "/authorize";
    public const string AuthorizeComplete = "/authorize/complete";
    public const string Token = "/token";
    public const string UserInfo = "/userinfo";
    public const string EndSession = "/end-session";
    public const string Persons = "/persons";
    public const string Health = "/healthz";
    public const string Access = "/access";
    public const string Stylesheet = "/site.css";
}
