namespace BelgianOidcMock.Oidc;

using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Pages;
using BelgianOidcMock.Persons;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

/// <summary>The OpenID Connect endpoints: discovery, keys, authorize, token, userinfo and end session.</summary>
internal static class OidcEndpoints
{
    public static IEndpointRouteBuilder MapOidcEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(EndpointPaths.Discovery, Discovery);
        app.MapGet(EndpointPaths.Jwks, Jwks);
        app.MapMethods(EndpointPaths.Authorize, [HttpMethods.Get, HttpMethods.Post], Authorize);
        app.MapPost(EndpointPaths.AuthorizeComplete, Complete);
        app.MapPost(EndpointPaths.Token, Token);
        app.MapMethods(EndpointPaths.UserInfo, [HttpMethods.Get, HttpMethods.Post], UserInfo);
        app.MapMethods(EndpointPaths.EndSession, [HttpMethods.Get, HttpMethods.Post], EndSession);
        return app;
    }

    public static string IssuerOf(HttpRequest request, MockOptions options) =>
        (string.IsNullOrWhiteSpace(options.Issuer)
            ? request.Scheme + Uri.SchemeDelimiter + request.Host + request.PathBase
            : options.Issuer).TrimEnd(TextValues.PathSeparator);

    private static IResult Discovery(HttpContext http, IOptions<MockOptions> options)
    {
        string issuer = IssuerOf(http.Request, options.Value);
        return Results.Json(new JsonObject
        {
            [DiscoveryNames.Issuer] = issuer,
            [DiscoveryNames.AuthorizationEndpoint] = issuer + EndpointPaths.Authorize,
            [DiscoveryNames.TokenEndpoint] = issuer + EndpointPaths.Token,
            [DiscoveryNames.UserInfoEndpoint] = issuer + EndpointPaths.UserInfo,
            [DiscoveryNames.JwksUri] = issuer + EndpointPaths.Jwks,
            [DiscoveryNames.EndSessionEndpoint] = issuer + EndpointPaths.EndSession,
            [DiscoveryNames.ResponseTypesSupported] = Array(ProtocolValues.ResponseTypeCode),
            [DiscoveryNames.ResponseModesSupported] = Array(ProtocolValues.ResponseModeQuery, ProtocolValues.ResponseModeFormPost),
            [DiscoveryNames.GrantTypesSupported] = Array(ProtocolValues.GrantTypeAuthorizationCode),
            [DiscoveryNames.SubjectTypesSupported] = Array(ProtocolValues.SubjectTypePublic),
            [DiscoveryNames.IdTokenSigningAlgorithmsSupported] = Array(ProtocolValues.SigningAlgorithm),
            [DiscoveryNames.ScopesSupported] = Array(ScopeNames.OpenId, ScopeNames.Profile),
            [DiscoveryNames.ClaimsSupported] = Array(
            [
                ClaimNames.Subject, ClaimNames.Issuer, ClaimNames.Audience, ClaimNames.Expires, ClaimNames.IssuedAt,
                ClaimNames.AuthTime, ClaimNames.Nonce, ClaimNames.AuthenticationContext, .. ClaimNames.Profile,
            ]),
            [DiscoveryNames.AcrValuesSupported] = Array([.. SignInMethods.All.Select(method => method.ToValue())]),
            [DiscoveryNames.TokenEndpointAuthMethodsSupported] = Array(
                ProtocolValues.ClientAuthSecretBasic, ProtocolValues.ClientAuthSecretPost, ProtocolValues.ClientAuthNone),
            [DiscoveryNames.CodeChallengeMethodsSupported] = Array(ProtocolValues.PkceS256, ProtocolValues.PkcePlain),
            [DiscoveryNames.IssParameterSupported] = true,
            [DiscoveryNames.ClaimsParameterSupported] = false,
            [DiscoveryNames.RequestParameterSupported] = false,
        });
    }

    private static IResult Jwks(SigningKeys keys) =>
        Results.Json(new JsonObject { [DiscoveryNames.Keys] = new JsonArray(keys.PublicJwk.DeepClone()) });

    private static async Task<IResult> Authorize(
        HttpContext http,
        ClientRegistry clients,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        IOptions<MockOptions> options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        AuthorizeParameters parameters = await AuthorizeParameters.ReadAsync(http.Request);
        return Validate(http, parameters, clients) switch
        {
            RejectedRequest rejected => rejected.Response,
            ValidatedRequest request => StartSignIn(http, request, parameters, persons, codes, options.Value, time, loggers),
        };
    }

    /// <summary>Returns the error asked for with <c>mock_error</c>, signs in the <c>login_hint</c> person, or shows the sign-in page.</summary>
    private static IResult StartSignIn(
        HttpContext http,
        ValidatedRequest request,
        AuthorizeParameters parameters,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        MockOptions options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        if (parameters[MockParameterNames.Error] is { Length: > 0 } mockError)
        {
            return Respond(http, request, ErrorValues(mockError, parameters[MockParameterNames.ErrorDescription] ?? Messages.MockErrorDefault));
        }

        SignInMethod method = SignInMethods.FromAcrValues(parameters[OidcParameterNames.AcrValues]) ?? SignInMethod.Itsme;
        if (parameters[OidcParameterNames.LoginHint] is not { Length: > 0 } personId)
        {
            return PageResults.Page<SignInPage>(http, new Dictionary<string, object?>
            {
                [nameof(SignInPage.ClientId)] = request.Client.ClientId,
                [nameof(SignInPage.RedirectUri)] = request.RedirectUri,
                [nameof(SignInPage.HiddenFields)] = parameters.RequestValues,
                [nameof(SignInPage.Persons)] = PageModels.PersonRows(persons),
                [nameof(SignInPage.Method)] = method,
            });
        }

        return Issue(http, request, parameters, personId, method, persons, codes, options, time, loggers);
    }

    private static async Task<IResult> Complete(
        HttpContext http,
        ClientRegistry clients,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        IOptions<MockOptions> options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        AuthorizeParameters parameters = await AuthorizeParameters.ReadAsync(http.Request);
        return Validate(http, parameters, clients) switch
        {
            RejectedRequest rejected => rejected.Response,
            ValidatedRequest request => CompleteSignIn(http, request, parameters, persons, codes, options.Value, time, loggers),
        };
    }

    /// <summary>Signs in the person and method chosen on the sign-in page.</summary>
    private static IResult CompleteSignIn(
        HttpContext http,
        ValidatedRequest request,
        AuthorizeParameters parameters,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        MockOptions options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        if (parameters[MockParameterNames.Person] is not { Length: > 0 } personId)
        {
            return PageResults.Error(http, Messages.NoPersonTitle, Messages.NoPerson);
        }

        SignInMethods.TryParse(parameters[MockParameterNames.Method], out SignInMethod method);
        return Issue(http, request, parameters, personId, method, persons, codes, options, time, loggers);
    }

    private static IResult Issue(
        HttpContext http,
        ValidatedRequest request,
        AuthorizeParameters parameters,
        string personId,
        SignInMethod method,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        MockOptions options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        PersonChoice choice = PersonChoice.Parse(personId);
        return ClaimsBuilder.Build(choice, method, parameters, persons, options.AllowClaimOverrides) switch
        {
            ResolvedClaims resolved => IssueCode(http, request, personId, method, resolved, codes, options, time, loggers),
            ClaimsProblem problem => Respond(http, request, ErrorValues(OAuthErrors.InvalidRequest, problem.Message)),
            CancelledSignIn => Respond(http, request, ErrorValues(OAuthErrors.AccessDenied, Messages.UserCancelled)),
        };
    }

    private static IResult IssueCode(
        HttpContext http,
        ValidatedRequest request,
        string personId,
        SignInMethod method,
        ResolvedClaims resolved,
        AuthorizationCodeStore codes,
        MockOptions options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        DateTimeOffset now = time.GetUtcNow();
        string code = codes.Add(new AuthorizationGrant(
            request.Client.ClientId,
            request.RedirectUri,
            request.Scope,
            request.Nonce,
            request.CodeChallenge,
            request.CodeChallenge is null ? null : request.CodeChallengeMethod ?? ProtocolValues.PkcePlain,
            method,
            personId,
            resolved.Claims,
            now,
            now.AddSeconds(options.CodeLifetimeSeconds)));

        loggers.CreateLogger(typeof(OidcEndpoints)).LogInformation(
            Messages.LogSignedIn, personId, method.ToValue(), request.Client.ClientId);

        return Respond(http, request, [new(OidcParameterNames.Code, code)]);
    }

    /// <summary>
    /// Checks the client and redirect URI first: when either is wrong the error is shown on a page and never sent
    /// to the redirect URI. Other errors go back to the client.
    /// </summary>
    private static AuthorizeValidation Validate(HttpContext http, AuthorizeParameters parameters, ClientRegistry clients)
    {
        string? clientId = parameters[OidcParameterNames.ClientId];
        MockClient? client = clients.Find(clientId);
        if (client is null)
        {
            return new RejectedRequest(PageResults.Error(http, Messages.UnknownClientTitle, Format(Messages.UnknownClientFormat, clientId)));
        }

        string? redirectUri = parameters[OidcParameterNames.RedirectUri];
        if (redirectUri is null || !ClientRegistry.IsRedirectAllowed(client, redirectUri))
        {
            return new RejectedRequest(PageResults.Error(http, Messages.RedirectNotAllowedTitle, Format(Messages.RedirectNotAllowedFormat, redirectUri, client.ClientId)));
        }

        string responseMode = parameters[OidcParameterNames.ResponseMode] ?? ProtocolValues.ResponseModeQuery;
        ValidatedRequest request = new(
            client,
            redirectUri,
            responseMode == ProtocolValues.ResponseModeFormPost ? ResponseMode.FormPost : ResponseMode.Query,
            parameters[OidcParameterNames.Scope] ?? string.Empty,
            parameters[OidcParameterNames.State],
            parameters[OidcParameterNames.Nonce],
            NullIfEmpty(parameters[OidcParameterNames.CodeChallenge]),
            NullIfEmpty(parameters[OidcParameterNames.CodeChallengeMethod]));

        string? problem = null;
        string code = OAuthErrors.InvalidRequest;
        string challengeMethod = request.CodeChallengeMethod ?? ProtocolValues.PkcePlain;
        if (responseMode != ProtocolValues.ResponseModeQuery && responseMode != ProtocolValues.ResponseModeFormPost)
        {
            problem = Messages.ResponseModeInvalid;
        }
        else if (parameters[OidcParameterNames.ResponseType] != ProtocolValues.ResponseTypeCode)
        {
            (code, problem) = (OAuthErrors.UnsupportedResponseType, Messages.ResponseTypeInvalid);
        }
        else if (!Scopes.Has(request.Scope, ScopeNames.OpenId))
        {
            (code, problem) = (OAuthErrors.InvalidScope, Messages.OpenIdScopeMissing);
        }
        else if (client.ClientSecret is null && request.CodeChallenge is null)
        {
            problem = Messages.PkceRequired;
        }
        else if (request.CodeChallenge is not null
            && challengeMethod != ProtocolValues.PkceS256 && challengeMethod != ProtocolValues.PkcePlain)
        {
            problem = Messages.PkceMethodInvalid;
        }

        if (problem is not null)
        {
            return new RejectedRequest(Respond(http, request, ErrorValues(code, problem)));
        }

        return request;
    }

    private static IResult Respond(HttpContext http, ValidatedRequest request, List<KeyValuePair<string, string?>> values)
    {
        if (request.State is not null)
        {
            values.Add(new(OidcParameterNames.State, request.State));
        }

        MockOptions options = http.RequestServices.GetRequiredService<IOptions<MockOptions>>().Value;
        values.Add(new(OidcParameterNames.Issuer, IssuerOf(http.Request, options)));

        return request.ResponseMode == ResponseMode.FormPost
            ? PageResults.FormPost(http, request.RedirectUri, values)
            : Results.Redirect(QueryHelpers.AddQueryString(request.RedirectUri, values));
    }

    private static async Task<IResult> Token(
        HttpContext http, ClientRegistry clients, AuthorizationCodeStore codes, TokenFactory tokens, IOptions<MockOptions> options)
    {
        http.Response.Headers.CacheControl = HttpValues.NoStore;
        if (!http.Request.HasFormContentType)
        {
            return TokenError(OAuthErrors.InvalidRequest, Messages.TokenRequestNotForm);
        }

        IFormCollection form = await http.Request.ReadFormAsync();
        if (form[OidcParameterNames.GrantType].ToString() != ProtocolValues.GrantTypeAuthorizationCode)
        {
            return TokenError(OAuthErrors.UnsupportedGrantType, Messages.GrantTypeInvalid);
        }

        (string? clientId, string? secret) = ClientCredentials(http.Request, form);
        MockClient? client = clients.Find(clientId);
        if (client is null)
        {
            return TokenError(OAuthErrors.InvalidClient, Messages.ClientUnknown, StatusCodes.Status401Unauthorized);
        }

        if (client.ClientSecret is not null && !SecretEquals(client.ClientSecret, secret))
        {
            return TokenError(OAuthErrors.InvalidClient, Messages.ClientSecretWrong, StatusCodes.Status401Unauthorized);
        }

        AuthorizationGrant? grant = codes.Redeem(form[OidcParameterNames.Code].ToString());
        if (grant is null)
        {
            return TokenError(OAuthErrors.InvalidGrant, Messages.CodeInvalid);
        }

        if (grant.ClientId != client.ClientId)
        {
            return TokenError(OAuthErrors.InvalidGrant, Messages.CodeOtherClient);
        }

        if (grant.RedirectUri != form[OidcParameterNames.RedirectUri].ToString())
        {
            return TokenError(OAuthErrors.InvalidGrant, Messages.RedirectUriMismatch);
        }

        if (grant.CodeChallenge is not null
            && !PkceMatches(grant.CodeChallenge, grant.CodeChallengeMethod!, form[OidcParameterNames.CodeVerifier].ToString()))
        {
            return TokenError(OAuthErrors.InvalidGrant, Messages.PkceMismatch);
        }

        TokenSet set = tokens.Issue(IssuerOf(http.Request, options.Value), grant);
        return Results.Json(new JsonObject
        {
            [OidcParameterNames.AccessToken] = set.AccessToken,
            [OidcParameterNames.TokenType] = ProtocolValues.TokenTypeBearer,
            [OidcParameterNames.ExpiresIn] = set.ExpiresIn,
            [OidcParameterNames.IdToken] = set.IdToken,
            [OidcParameterNames.Scope] = grant.Scope,
        });
    }

    private static async Task<IResult> UserInfo(HttpContext http, TokenFactory tokens, IOptions<MockOptions> options)
    {
        string? token = null;
        string header = http.Request.Headers.Authorization.ToString();
        if (header.StartsWith(HttpValues.BearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            token = header[HttpValues.BearerScheme.Length..].Trim();
        }
        else if (HttpMethods.IsPost(http.Request.Method) && http.Request.HasFormContentType)
        {
            token = (await http.Request.ReadFormAsync())[OidcParameterNames.AccessToken].ToString();
        }

        JsonObject? payload = string.IsNullOrEmpty(token)
            ? null
            : await tokens.ReadAccessTokenAsync(IssuerOf(http.Request, options.Value), token);
        if (payload is null)
        {
            http.Response.Headers.WWWAuthenticate = HttpValues.InvalidTokenChallenge;
            return Results.Unauthorized();
        }

        JsonObject result = new() { [ClaimNames.Subject] = payload[ClaimNames.Subject]?.DeepClone() };
        foreach (string claim in ClaimNames.Profile)
        {
            if (payload.TryGetPropertyValue(claim, out JsonNode? value))
            {
                result[claim] = value?.DeepClone();
            }
        }

        return Results.Json(result);
    }

    /// <summary>
    /// RP-initiated logout. The mock keeps no session, so this only confirms the sign-out and, when allowed, sends
    /// the browser back to the client.
    /// </summary>
    private static async Task<IResult> EndSession(
        HttpContext http, ClientRegistry clients, TokenFactory tokens, IOptions<MockOptions> options, ILoggerFactory loggers)
    {
        AuthorizeParameters parameters = await AuthorizeParameters.ReadAsync(http.Request);
        EndSessionOutcome outcome = await DecideEndSessionAsync(http, parameters, clients, tokens, options.Value);
        ILogger logger = loggers.CreateLogger(typeof(OidcEndpoints));
        return outcome switch
        {
            PostLogoutRedirect redirect => RedirectAfterLogout(redirect, logger),
            SignedOutWithoutRedirect signedOut => SignedOut(http, signedOut),
            LogoutRejected rejected => PageResults.Error(http, rejected.Title, rejected.Message),
        };
    }

    /// <summary>
    /// Redirects only to a post-logout redirect URI registered for the client. The client comes from a valid
    /// <c>id_token_hint</c> (signed here, any age) or, without a hint, from <c>client_id</c>.
    /// </summary>
    private static async Task<EndSessionOutcome> DecideEndSessionAsync(
        HttpContext http, AuthorizeParameters parameters, ClientRegistry clients, TokenFactory tokens, MockOptions options)
    {
        string? hint = NullIfEmpty(parameters[OidcParameterNames.IdTokenHint]);
        string? clientId = NullIfEmpty(parameters[OidcParameterNames.ClientId]);
        string? target = NullIfEmpty(parameters[OidcParameterNames.PostLogoutRedirectUri]);

        string? hintClientId = hint is null ? null : await tokens.ReadIdTokenHintAudienceAsync(IssuerOf(http.Request, options), hint);
        if (hintClientId is not null && clientId is not null && !string.Equals(hintClientId, clientId, StringComparison.Ordinal))
        {
            return new LogoutRejected(Messages.LogoutClientMismatchTitle, Messages.LogoutClientMismatch);
        }

        // A hint that is not valid identifies no one, even next to a client_id.
        MockClient? client = clients.Find(hint is null ? clientId : hintClientId);
        if (target is null)
        {
            return new SignedOutWithoutRedirect(null);
        }

        if (client is null || !ClientRegistry.IsPostLogoutRedirectAllowed(client, target))
        {
            return new SignedOutWithoutRedirect(target);
        }

        return new PostLogoutRedirect(client.ClientId, target, NullIfEmpty(parameters[OidcParameterNames.State]));
    }

    private static IResult RedirectAfterLogout(PostLogoutRedirect redirect, ILogger logger)
    {
        logger.LogInformation(Messages.LogSignedOut, redirect.ClientId, redirect.Uri);
        return Results.Redirect(redirect.State is null
            ? redirect.Uri
            : QueryHelpers.AddQueryString(redirect.Uri, OidcParameterNames.State, redirect.State));
    }

    private static IResult SignedOut(HttpContext http, SignedOutWithoutRedirect signedOut) =>
        PageResults.Page<SignedOutPage>(http, new Dictionary<string, object?>
        {
            [nameof(SignedOutPage.Note)] = signedOut.RefusedUri is null
                ? null
                : Format(Messages.SignedOutNoRedirectFormat, signedOut.RefusedUri),
        });

    private static (string? ClientId, string? Secret) ClientCredentials(HttpRequest request, IFormCollection form)
    {
        string header = request.Headers.Authorization.ToString();
        if (!header.StartsWith(HttpValues.BasicScheme, StringComparison.OrdinalIgnoreCase))
        {
            return (NullIfEmpty(form[OidcParameterNames.ClientId].ToString()), NullIfEmpty(form[OidcParameterNames.ClientSecret].ToString()));
        }

        try
        {
            string raw = Encoding.UTF8.GetString(Convert.FromBase64String(header[HttpValues.BasicScheme.Length..].Trim()));
            int colon = raw.IndexOf(TextValues.CredentialSeparator, StringComparison.Ordinal);
            return colon < 0
                ? (null, null)
                : (Uri.UnescapeDataString(raw[..colon]), Uri.UnescapeDataString(raw[(colon + 1)..]));
        }
        catch (FormatException)
        {
            return (null, null);
        }
    }

    private static bool SecretEquals(string expected, string? actual) =>
        actual is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));

    private static bool PkceMatches(string challenge, string method, string? verifier)
    {
        if (string.IsNullOrEmpty(verifier))
        {
            return false;
        }

        string expected = method == ProtocolValues.PkceS256
            ? Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            : verifier;
        return string.Equals(expected, challenge, StringComparison.Ordinal);
    }

    private static IResult TokenError(string error, string description, int status = StatusCodes.Status400BadRequest) =>
        Results.Json(
            new JsonObject { [OidcParameterNames.Error] = error, [OidcParameterNames.ErrorDescription] = description },
            statusCode: status);

    private static List<KeyValuePair<string, string?>> ErrorValues(string error, string description) =>
        [new(OidcParameterNames.Error, error), new(OidcParameterNames.ErrorDescription, description)];

    private static JsonArray Array(params string[] values) => new([.. values.Select(value => (JsonNode?)value)]);

    private static string Format(string format, params object?[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, format, arguments);

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
