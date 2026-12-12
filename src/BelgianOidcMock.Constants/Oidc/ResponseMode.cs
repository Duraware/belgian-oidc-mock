namespace BelgianOidcMock.Constants.Oidc;

/// <summary>How the authorization response goes back to the client.</summary>
public enum ResponseMode
{
    /// <summary>A redirect with the values in the query string.</summary>
    Query,

    /// <summary>A page that posts the values to the redirect URI.</summary>
    FormPost,
}
