namespace BelgianOidcMock.Constants.Oidc;

/// <summary>Fixed protocol values: response types, grant types, PKCE methods, token types and the like.</summary>
public static class ProtocolValues
{
    public const string ResponseTypeCode = "code";
    public const string GrantTypeAuthorizationCode = "authorization_code";
    public const string ResponseModeQuery = "query";
    public const string ResponseModeFormPost = "form_post";
    public const string PkceS256 = "S256";
    public const string PkcePlain = "plain";
    public const string TokenTypeBearer = "Bearer";
    public const string AccessTokenType = "at+jwt";
    public const string SigningAlgorithm = "RS256";
    public const string SubjectTypePublic = "public";
    public const string ClientAuthSecretBasic = "client_secret_basic";
    public const string ClientAuthSecretPost = "client_secret_post";
    public const string ClientAuthNone = "none";
    public const string KeyTypeRsa = "RSA";
    public const string KeyUseSignature = "sig";
}
