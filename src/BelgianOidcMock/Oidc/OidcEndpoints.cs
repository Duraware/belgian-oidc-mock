using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BelgianOidcMock.Pages;
using BelgianOidcMock.Persons;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace BelgianOidcMock.Oidc;

/// <summary>The OpenID Connect endpoints: discovery, keys, authorize, token and userinfo.</summary>
public static class OidcEndpoints
{
    public static IEndpointRouteBuilder MapOidcEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/.well-known/openid-configuration", Discovery);
        app.MapGet("/jwks", (SigningKeys keys) => Results.Json(new JsonObject { ["keys"] = new JsonArray(keys.PublicJwk.DeepClone()) }));
        app.MapMethods("/authorize", [HttpMethods.Get, HttpMethods.Post], Authorize);
        app.MapPost("/authorize/complete", Complete);
        app.MapPost("/token", Token);
        app.MapMethods("/userinfo", [HttpMethods.Get, HttpMethods.Post], UserInfo);
        return app;
    }

    public static string IssuerOf(HttpRequest request, MockOptions options) =>
        (string.IsNullOrWhiteSpace(options.Issuer)
            ? $"{request.Scheme}://{request.Host}{request.PathBase}"
            : options.Issuer).TrimEnd('/');

    private static IResult Discovery(HttpContext http, IOptions<MockOptions> options)
    {
        var issuer = IssuerOf(http.Request, options.Value);
        return Results.Json(new JsonObject
        {
            ["issuer"] = issuer,
            ["authorization_endpoint"] = $"{issuer}/authorize",
            ["token_endpoint"] = $"{issuer}/token",
            ["userinfo_endpoint"] = $"{issuer}/userinfo",
            ["jwks_uri"] = $"{issuer}/jwks",
            ["response_types_supported"] = Array("code"),
            ["response_modes_supported"] = Array("query", "form_post"),
            ["grant_types_supported"] = Array("authorization_code"),
            ["subject_types_supported"] = Array("public"),
            ["id_token_signing_alg_values_supported"] = Array("RS256"),
            ["scopes_supported"] = Array("openid", "profile"),
            ["claims_supported"] = Array(["sub", "iss", "aud", "exp", "iat", "auth_time", "nonce", "acr", .. ProfileClaims.All]),
            ["acr_values_supported"] = Array([.. SignInMethods.All]),
            ["token_endpoint_auth_methods_supported"] = Array("client_secret_basic", "client_secret_post", "none"),
            ["code_challenge_methods_supported"] = Array("S256", "plain"),
            ["authorization_response_iss_parameter_supported"] = true,
            ["claims_parameter_supported"] = false,
            ["request_parameter_supported"] = false,
        });
    }

    private static async Task<IResult> Authorize(
        HttpContext http,
        ClientRegistry clients,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        IOptions<MockOptions> options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        var parameters = await AuthorizeParameters.ReadAsync(http.Request);
        var (request, error) = Validate(http, parameters, clients);
        if (request is null)
        {
            return error!;
        }

        if (parameters["mock_error"] is { Length: > 0 } mockError)
        {
            return Respond(http, request, ErrorValues(mockError, parameters["mock_error_description"] ?? "Error asked for with mock_error."));
        }

        var method = SignInMethods.FromAcrValues(parameters["acr_values"]);
        if (parameters["login_hint"] is not { Length: > 0 } personId)
        {
            return PageResults.Page<SignInPage>(http, new Dictionary<string, object?>
            {
                [nameof(SignInPage.Request)] = request,
                [nameof(SignInPage.Parameters)] = parameters,
                [nameof(SignInPage.Catalog)] = persons,
                [nameof(SignInPage.Method)] = method ?? SignInMethods.Itsme,
            });
        }

        return Issue(http, request, parameters, personId, method ?? SignInMethods.Itsme, persons, codes, options.Value, time, loggers);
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
        var parameters = await AuthorizeParameters.ReadAsync(http.Request);
        var (request, error) = Validate(http, parameters, clients);
        if (request is null)
        {
            return error!;
        }

        if (parameters["mock_person"] is not { Length: > 0 } personId)
        {
            return PageResults.Error(http, "No person chosen", "Choose a test person on the sign-in page.");
        }

        var method = SignInMethods.IsKnown(parameters["mock_method"]) ? parameters["mock_method"]! : SignInMethods.Itsme;
        return Issue(http, request, parameters, personId, method, persons, codes, options.Value, time, loggers);
    }

    private static IResult Issue(
        HttpContext http,
        ValidatedRequest request,
        AuthorizeParameters parameters,
        string personId,
        string method,
        PersonCatalog persons,
        AuthorizationCodeStore codes,
        MockOptions options,
        TimeProvider time,
        ILoggerFactory loggers)
    {
        if (personId.Equals(PersonCatalog.CancelId, StringComparison.OrdinalIgnoreCase))
        {
            return Respond(http, request, ErrorValues("access_denied", "The user cancelled the sign-in."));
        }

        var (claims, problem) = ClaimsBuilder.Build(personId, method, parameters, persons, options.AllowClaimOverrides);
        if (claims is null)
        {
            return Respond(http, request, ErrorValues("invalid_request", problem!));
        }

        var now = time.GetUtcNow();
        var code = codes.Add(new AuthorizationGrant(
            request.Client.ClientId,
            request.RedirectUri,
            request.Scope,
            request.Nonce,
            request.CodeChallenge,
            request.CodeChallenge is null ? null : request.CodeChallengeMethod ?? "plain",
            method,
            personId,
            claims,
            now,
            now.AddSeconds(options.CodeLifetimeSeconds)));

        loggers.CreateLogger(typeof(OidcEndpoints)).LogInformation(
            "Signed in test person {PersonId} with {Method} for client {ClientId}", personId, method, request.Client.ClientId);

        return Respond(http, request, [new("code", code)]);
    }

    /// <summary>
    /// Checks the client and redirect URI first: when either is wrong the error is shown on a page and never sent
    /// to the redirect URI. Other errors go back to the client.
    /// </summary>
    private static (ValidatedRequest? Request, IResult? Error) Validate(HttpContext http, AuthorizeParameters parameters, ClientRegistry clients)
    {
        var client = clients.Find(parameters["client_id"]);
        if (client is null)
        {
            return (null, PageResults.Error(http, "Unknown client", $"No client with client_id '{parameters["client_id"]}' is set up on this mock."));
        }

        var redirectUri = parameters["redirect_uri"];
        if (redirectUri is null || !ClientRegistry.IsRedirectAllowed(client, redirectUri))
        {
            return (null, PageResults.Error(http, "Redirect URI not allowed", $"'{redirectUri}' is not a redirect URI of client '{client.ClientId}'."));
        }

        var responseMode = parameters["response_mode"] ?? "query";
        var request = new ValidatedRequest(
            client,
            redirectUri,
            responseMode == "form_post" ? "form_post" : "query",
            parameters["scope"] ?? "",
            parameters["state"],
            parameters["nonce"],
            NullIfEmpty(parameters["code_challenge"]),
            NullIfEmpty(parameters["code_challenge_method"]));

        string? problem = null;
        string code = "invalid_request";
        if (responseMode is not ("query" or "form_post"))
        {
            problem = "response_mode must be query or form_post.";
        }
        else if (parameters["response_type"] != "code")
        {
            (code, problem) = ("unsupported_response_type", "Only response_type=code is supported.");
        }
        else if (!Scopes.Has(request.Scope, "openid"))
        {
            (code, problem) = ("invalid_scope", "The openid scope is required.");
        }
        else if (client.ClientSecret is null && request.CodeChallenge is null)
        {
            problem = "A public client (no secret) must use PKCE: send code_challenge.";
        }
        else if (request.CodeChallenge is not null && (request.CodeChallengeMethod ?? "plain") is not ("S256" or "plain"))
        {
            problem = "code_challenge_method must be S256 or plain.";
        }

        return problem is null ? (request, null) : (null, Respond(http, request, ErrorValues(code, problem)));
    }

    private static IResult Respond(HttpContext http, ValidatedRequest request, List<KeyValuePair<string, string?>> values)
    {
        if (request.State is not null)
        {
            values.Add(new("state", request.State));
        }

        values.Add(new("iss", IssuerOf(http.Request, http.RequestServices.GetRequiredService<IOptions<MockOptions>>().Value)));

        return request.ResponseMode == "form_post"
            ? PageResults.FormPost(http, request.RedirectUri, values)
            : Results.Redirect(QueryHelpers.AddQueryString(request.RedirectUri, values));
    }

    private static async Task<IResult> Token(
        HttpContext http, ClientRegistry clients, AuthorizationCodeStore codes, TokenFactory tokens, IOptions<MockOptions> options)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!http.Request.HasFormContentType)
        {
            return TokenError("invalid_request", "Send the token request as application/x-www-form-urlencoded.");
        }

        var form = await http.Request.ReadFormAsync();
        if (form["grant_type"].ToString() != "authorization_code")
        {
            return TokenError("unsupported_grant_type", "Only grant_type=authorization_code is supported.");
        }

        var (clientId, secret) = ClientCredentials(http.Request, form);
        var client = clients.Find(clientId);
        if (client is null)
        {
            return TokenError("invalid_client", "Unknown client.", StatusCodes.Status401Unauthorized);
        }

        if (client.ClientSecret is not null && !SecretEquals(client.ClientSecret, secret))
        {
            return TokenError("invalid_client", "Wrong or missing client secret.", StatusCodes.Status401Unauthorized);
        }

        var grant = codes.Redeem(form["code"].ToString());
        if (grant is null)
        {
            return TokenError("invalid_grant", "The code is unknown, expired or already used.");
        }

        if (grant.ClientId != client.ClientId)
        {
            return TokenError("invalid_grant", "The code was issued to another client.");
        }

        if (grant.RedirectUri != form["redirect_uri"].ToString())
        {
            return TokenError("invalid_grant", "redirect_uri differs from the one in the authorization request.");
        }

        if (grant.CodeChallenge is not null && !PkceMatches(grant.CodeChallenge, grant.CodeChallengeMethod!, form["code_verifier"].ToString()))
        {
            return TokenError("invalid_grant", "The code_verifier does not match the code_challenge.");
        }

        var set = tokens.Issue(IssuerOf(http.Request, options.Value), grant);
        return Results.Json(new JsonObject
        {
            ["access_token"] = set.AccessToken,
            ["token_type"] = "Bearer",
            ["expires_in"] = set.ExpiresIn,
            ["id_token"] = set.IdToken,
            ["scope"] = grant.Scope,
        });
    }

    private static async Task<IResult> UserInfo(HttpContext http, TokenFactory tokens, IOptions<MockOptions> options)
    {
        string? token = null;
        var header = http.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            token = header["Bearer ".Length..].Trim();
        }
        else if (HttpMethods.IsPost(http.Request.Method) && http.Request.HasFormContentType)
        {
            token = (await http.Request.ReadFormAsync())["access_token"].ToString();
        }

        var payload = string.IsNullOrEmpty(token) ? null : await tokens.ReadAccessTokenAsync(IssuerOf(http.Request, options.Value), token);
        if (payload is null)
        {
            http.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
            return Results.Unauthorized();
        }

        var result = new JsonObject { ["sub"] = payload["sub"]?.DeepClone() };
        foreach (var claim in ProfileClaims.All)
        {
            if (payload.TryGetPropertyValue(claim, out var value))
            {
                result[claim] = value?.DeepClone();
            }
        }

        return Results.Json(result);
    }

    private static (string? ClientId, string? Secret) ClientCredentials(HttpRequest request, IFormCollection form)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return (NullIfEmpty(form["client_id"].ToString()), NullIfEmpty(form["client_secret"].ToString()));
        }

        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(header["Basic ".Length..].Trim()));
            var colon = raw.IndexOf(':');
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

        var expected = method == "S256"
            ? Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            : verifier;
        return string.Equals(expected, challenge, StringComparison.Ordinal);
    }

    private static IResult TokenError(string error, string description, int status = StatusCodes.Status400BadRequest) =>
        Results.Json(new JsonObject { ["error"] = error, ["error_description"] = description }, statusCode: status);

    private static List<KeyValuePair<string, string?>> ErrorValues(string error, string description) =>
        [new("error", error), new("error_description", description)];

    private static JsonArray Array(params string[] values) => new([.. values.Select(v => (JsonNode?)v)]);

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
