namespace BelgianOidcMock.Constants.Oidc;

/// <summary>Names of the claims in the tokens and the userinfo response.</summary>
public static class ClaimNames
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string GivenName = "given_name";
    public const string FamilyName = "family_name";
    public const string Birthdate = "birthdate";
    public const string Gender = "gender";
    public const string Issuer = "iss";
    public const string Audience = "aud";
    public const string Expires = "exp";
    public const string IssuedAt = "iat";
    public const string AuthTime = "auth_time";
    public const string Nonce = "nonce";
    public const string AuthenticationContext = "acr";
    public const string ClientId = "client_id";
    public const string Scope = "scope";
    public const string TokenId = "jti";

    /// <summary>The person claims of the <c>profile</c> scope that the mock returns.</summary>
    public static readonly IReadOnlyList<string> Profile = [Name, GivenName, FamilyName, Birthdate, Gender];
}
