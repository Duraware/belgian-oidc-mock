namespace BelgianOidcMock.Constants.Web;

/// <summary>Texts the mock returns or logs. Names ending in <c>Format</c> take arguments ({0}, {1}).</summary>
public static class Messages
{
    // Error pages (never sent to the redirect URI)
    public const string UnknownClientTitle = "Unknown client";
    public const string UnknownClientFormat = "No client with client_id '{0}' is set up on this mock.";
    public const string RedirectNotAllowedTitle = "Redirect URI not allowed";
    public const string RedirectNotAllowedFormat = "'{0}' is not a redirect URI of client '{1}'.";
    public const string NoPersonTitle = "No person chosen";
    public const string NoPerson = "Choose a test person on the sign-in page.";
    public const string LogoutClientMismatchTitle = "Client mismatch";
    public const string LogoutClientMismatch = "client_id does not match the client the id_token_hint was issued to.";

    // Access gate
    public const string AccessTitle = "Password required";
    public const string AccessIntro = "This mock is protected. Enter its access password to continue.";
    public const string AccessWrongPassword = "Wrong password.";
    public const string AccessTooManyAttempts = "Too many attempts. Wait a minute and try again.";

    // Signed-out page (end session)
    public const string SignedOutTitle = "Signed out";
    public const string SignedOut = "The mock keeps no session, so there is nothing to end here. Sign out of your app as well.";
    public const string SignedOutNoRedirectFormat =
        "Not sent back to '{0}': it is not a post-logout redirect URI of the client, or the client could not be identified.";

    // Authorization errors sent back to the client
    public const string MockErrorDefault = "Error asked for with mock_error.";
    public const string UserCancelled = "The user cancelled the sign-in.";
    public const string ResponseModeInvalid = "response_mode must be query or form_post.";
    public const string ResponseTypeInvalid = "Only response_type=code is supported.";
    public const string OpenIdScopeMissing = "The openid scope is required.";
    public const string PkceRequired = "A public client (no secret) must use PKCE: send code_challenge.";
    public const string PkceMethodInvalid = "code_challenge_method must be S256 or plain.";
    public const string CustomPersonIncomplete =
        "A custom person needs a given name or a family name (custom_given_name, custom_family_name).";
    public const string UnknownPersonFormat = "Unknown test person '{0}'. GET /persons lists them.";
    public const string OverridesDisabled = "Claim overrides are turned off on this mock (Mock:AllowClaimOverrides).";
    public const string SubjectCannotBeOmitted = "The sub claim cannot be omitted.";

    // Token endpoint errors
    public const string TokenRequestNotForm = "Send the token request as application/x-www-form-urlencoded.";
    public const string GrantTypeInvalid = "Only grant_type=authorization_code is supported.";
    public const string ClientUnknown = "Unknown client.";
    public const string ClientSecretWrong = "Wrong or missing client secret.";
    public const string CodeInvalid = "The code is unknown, expired or already used.";
    public const string CodeOtherClient = "The code was issued to another client.";
    public const string RedirectUriMismatch = "redirect_uri differs from the one in the authorization request.";
    public const string PkceMismatch = "The code_verifier does not match the code_challenge.";

    // Start-up
    public const string ClientsInvalid = "Every client needs a ClientId and at least one RedirectUri.";
    public const string LifetimesInvalid = "Lifetimes must be positive.";
    public const string PersonsResourceMissing = "The built-in persons.json resource is missing.";
    public const string PersonsFileNotObject = "The persons file must be a JSON object.";
    public const string PersonsArrayMissing = "The persons file needs a 'persons' array.";
    public const string PersonInvalid = "Every person needs an 'id' and a 'claims' object.";
    public const string PersonIdReservedFormat = "'{0}' is reserved and cannot be a person id.";
    public const string PersonIdDuplicateFormat = "Test person id '{0}' is used twice.";

    // Log messages (message templates)
    public const string LogSignedIn = "Signed in test person {PersonId} with {Method} for client {ClientId}";
    public const string LogSignedOut = "Signed out for client {ClientId}, back to {PostLogoutRedirectUri}";
    public const string LogWrongAccessPassword = "Access gate: wrong password";
    public const string LogNoAccessGate =
        "The issuer {Issuer} is not on localhost and Mock:AccessPassword is not set: anyone who can reach this mock can sign in as any test person.";
    public const string LogNoSigningKey =
        "No Mock:SigningKeyPem is configured, so a new signing key was made. Tokens issued before a restart will not validate.";
}
