namespace BelgianOidcMock.Constants.Oidc;

/// <summary>Field names of the discovery document (<c>/.well-known/openid-configuration</c>) and the key set.</summary>
public static class DiscoveryNames
{
    public const string Issuer = "issuer";
    public const string AuthorizationEndpoint = "authorization_endpoint";
    public const string TokenEndpoint = "token_endpoint";
    public const string UserInfoEndpoint = "userinfo_endpoint";
    public const string JwksUri = "jwks_uri";
    public const string EndSessionEndpoint = "end_session_endpoint";
    public const string ResponseTypesSupported = "response_types_supported";
    public const string ResponseModesSupported = "response_modes_supported";
    public const string GrantTypesSupported = "grant_types_supported";
    public const string SubjectTypesSupported = "subject_types_supported";
    public const string IdTokenSigningAlgorithmsSupported = "id_token_signing_alg_values_supported";
    public const string ScopesSupported = "scopes_supported";
    public const string ClaimsSupported = "claims_supported";
    public const string AcrValuesSupported = "acr_values_supported";
    public const string TokenEndpointAuthMethodsSupported = "token_endpoint_auth_methods_supported";
    public const string CodeChallengeMethodsSupported = "code_challenge_methods_supported";
    public const string IssParameterSupported = "authorization_response_iss_parameter_supported";
    public const string ClaimsParameterSupported = "claims_parameter_supported";
    public const string RequestParameterSupported = "request_parameter_supported";
    public const string Keys = "keys";
    public const string KeyType = "kty";
    public const string KeyUse = "use";
    public const string Algorithm = "alg";
    public const string KeyId = "kid";
    public const string Modulus = "n";
    public const string Exponent = "e";
}
