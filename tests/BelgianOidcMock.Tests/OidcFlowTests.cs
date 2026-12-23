namespace BelgianOidcMock.Tests;

using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Persons;
using Microsoft.Net.Http.Headers;

public sealed class OidcFlowTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const int PersonCount = 44;
    private const string PersonButton = "class=\"person\"";

    private readonly HttpClient mock = factory.CreateMockClient();

    [Fact]
    public async Task Discovery_describes_the_endpoints()
    {
        JsonNode discovery = JsonNode.Parse(await mock.GetStringAsync(EndpointPaths.Discovery))!;

        Assert.Equal(TestValues.Issuer, discovery[DiscoveryNames.Issuer]!.GetValue<string>());
        Assert.Equal(TestValues.Issuer + EndpointPaths.Authorize, discovery[DiscoveryNames.AuthorizationEndpoint]!.GetValue<string>());
        Assert.Equal(TestValues.Issuer + EndpointPaths.Token, discovery[DiscoveryNames.TokenEndpoint]!.GetValue<string>());
        Assert.Equal(TestValues.Issuer + EndpointPaths.Jwks, discovery[DiscoveryNames.JwksUri]!.GetValue<string>());
        Assert.Contains(ClaimNames.Gender, discovery[DiscoveryNames.ClaimsSupported]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    [Fact]
    public async Task Login_hint_returns_the_six_person_claims_in_a_signed_id_token()
    {
        JsonObject token = await Rp.IdTokenAsync(mock, Hint("p02"));

        Assert.Equal(PersonCatalog.SubjectFor(SignInMethod.Itsme, "p02"), token[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal("Françoise Lefèvre", token[ClaimNames.Name]!.GetValue<string>());
        Assert.Equal("Françoise", token[ClaimNames.GivenName]!.GetValue<string>());
        Assert.Equal("Lefèvre", token[ClaimNames.FamilyName]!.GetValue<string>());
        Assert.Equal("1962-11-03", token[ClaimNames.Birthdate]!.GetValue<string>());
        Assert.Equal(Genders.Female, token[ClaimNames.Gender]!.GetValue<string>());
        Assert.Equal(SignInMethodValues.Itsme, token[ClaimNames.AuthenticationContext]!.GetValue<string>());
        Assert.Equal(TestValues.Nonce, token[ClaimNames.Nonce]!.GetValue<string>());
    }

    [Fact]
    public async Task The_same_person_gets_another_stable_subject_per_method()
    {
        JsonObject itsme = await Rp.IdTokenAsync(mock, Hint("p11"));
        JsonObject eid = await Rp.IdTokenAsync(mock, Hint("p11", (OidcParameterNames.AcrValues, SignInMethodValues.Eid)));
        JsonObject again = await Rp.IdTokenAsync(mock, Hint("P11", (OidcParameterNames.AcrValues, SignInMethodValues.Eid)));

        Assert.NotEqual(itsme[ClaimNames.Subject]!.GetValue<string>(), eid[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal(eid[ClaimNames.Subject]!.GetValue<string>(), again[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal(SignInMethodValues.Eid, eid[ClaimNames.AuthenticationContext]!.GetValue<string>());
    }

    [Fact]
    public async Task Without_profile_scope_only_the_subject_is_returned()
    {
        JsonObject token = await Rp.IdTokenAsync(mock, Hint("p01", (OidcParameterNames.Scope, ScopeNames.OpenId)));

        Assert.NotNull(token[ClaimNames.Subject]);
        Assert.Null(token[ClaimNames.Name]);
        Assert.Null(token[ClaimNames.Birthdate]);
    }

    [Fact]
    public async Task Userinfo_returns_the_same_claims_for_the_access_token()
    {
        string code = await Rp.CodeAsync(mock, Hint("p14"));
        JsonNode tokens = JsonNode.Parse(await (await Rp.RedeemAsync(mock, code)).Content.ReadAsStringAsync())!;

        using HttpRequestMessage request = new(HttpMethod.Get, EndpointPaths.UserInfo);
        request.Headers.Authorization = Rp.Bearer(tokens[OidcParameterNames.AccessToken]!.GetValue<string>());
        HttpResponseMessage response = await mock.SendAsync(request);
        JsonNode userinfo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PersonCatalog.SubjectFor(SignInMethod.Itsme, "p14"), userinfo[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal("El Amrani", userinfo[ClaimNames.FamilyName]!.GetValue<string>());
        Assert.Equal(Genders.Male, userinfo[ClaimNames.Gender]!.GetValue<string>());
    }

    [Fact]
    public async Task Userinfo_refuses_a_missing_or_forged_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await mock.GetAsync(EndpointPaths.UserInfo)).StatusCode);

        using HttpRequestMessage request = new(HttpMethod.Get, EndpointPaths.UserInfo);
        request.Headers.Authorization = Rp.Bearer("eyJhbGciOiJub25lIn0.eyJzdWIiOiJ4In0.");
        Assert.Equal(HttpStatusCode.Unauthorized, (await mock.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task A_code_can_be_used_once()
    {
        string code = await Rp.CodeAsync(mock, Hint("p01"));

        Assert.Equal(HttpStatusCode.OK, (await Rp.RedeemAsync(mock, code)).StatusCode);
        HttpResponseMessage second = await Rp.RedeemAsync(mock, code);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains(OAuthErrors.InvalidGrant, await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Wrong_client_secret_is_refused()
    {
        string code = await Rp.CodeAsync(mock, Hint("p01"));

        HttpResponseMessage response = await Rp.RedeemAsync(mock, code, secret: "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(OAuthErrors.InvalidClient, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pkce_verifier_must_match()
    {
        (string verifier, string challenge) = Rp.Pkce();
        Dictionary<string, string?> pkce = Hint(
            "p01",
            (OidcParameterNames.CodeChallenge, challenge),
            (OidcParameterNames.CodeChallengeMethod, ProtocolValues.PkceS256));

        HttpResponseMessage wrong = await Rp.RedeemAsync(mock, await Rp.CodeAsync(mock, pkce), verifier: "not-the-verifier");
        HttpResponseMessage right = await Rp.RedeemAsync(mock, await Rp.CodeAsync(mock, pkce), verifier: verifier);

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
    }

    [Fact]
    public async Task Public_client_must_use_pkce_and_may_use_a_wildcard_port()
    {
        Dictionary<string, string> withoutPkce = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(
            Hint("p01"), TestValues.PublicClientId, TestValues.PublicRedirectUri)));
        Assert.Equal(OAuthErrors.InvalidRequest, withoutPkce[OidcParameterNames.Error]);

        (string verifier, string challenge) = Rp.Pkce();
        Dictionary<string, string> query = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(
            Hint("p01", (OidcParameterNames.CodeChallenge, challenge), (OidcParameterNames.CodeChallengeMethod, ProtocolValues.PkceS256)),
            TestValues.PublicClientId,
            TestValues.PublicRedirectUri)));
        HttpResponseMessage response = await Rp.RedeemAsync(
            mock, query[OidcParameterNames.Code], verifier, TestValues.PublicClientId, secret: null, TestValues.PublicRedirectUri);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.test/signin-oidc")]
    [InlineData("https://app.test/signin-oidc?x=1")]
    [InlineData("http://localhost:@evil.test/callback")]
    public async Task Unregistered_redirect_uri_shows_an_error_page_and_never_redirects(string redirectUri)
    {
        string clientId = redirectUri.Contains("localhost", StringComparison.Ordinal) ? TestValues.PublicClientId : TestValues.ClientId;
        HttpResponseMessage response = await mock.GetAsync(Rp.AuthorizeUrl(Hint("p01"), clientId, redirectUri));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Unknown_client_shows_an_error_page()
    {
        HttpResponseMessage response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>(), clientId: "nobody"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Form_post_returns_a_self_posting_form()
    {
        HttpResponseMessage response = await mock.GetAsync(Rp.AuthorizeUrl(
            Hint("p01", (OidcParameterNames.ResponseMode, ProtocolValues.ResponseModeFormPost))));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"action=\"{TestValues.RedirectUri}\"", html, StringComparison.Ordinal);
        Assert.Contains($"name=\"{OidcParameterNames.Code}\"", html, StringComparison.Ordinal);
        Assert.Contains($"name=\"{OidcParameterNames.State}\" value=\"{TestValues.State}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mock_error_is_returned_to_the_client()
    {
        Dictionary<string, string> query = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(
            new Dictionary<string, string?> { [MockParameterNames.Error] = OAuthErrors.AccessDenied })));

        Assert.Equal(OAuthErrors.AccessDenied, query[OidcParameterNames.Error]);
        Assert.Equal(TestValues.State, query[OidcParameterNames.State]);
    }

    [Fact]
    public async Task Claims_can_be_overridden_and_omitted()
    {
        JsonObject token = await Rp.IdTokenAsync(mock, Hint(
            "p01",
            (MockParameterNames.OverridePrefix + ClaimNames.GivenName, "Anneleen"),
            (MockParameterNames.OverridePrefix + ClaimNames.Birthdate, "2001-01-31"),
            (MockParameterNames.Omit, ClaimNames.Gender)));

        Assert.Equal("Anneleen", token[ClaimNames.GivenName]!.GetValue<string>());
        Assert.Equal("Anneleen Peeters", token[ClaimNames.Name]!.GetValue<string>());
        Assert.Equal("2001-01-31", token[ClaimNames.Birthdate]!.GetValue<string>());
        Assert.Null(token[ClaimNames.Gender]);
    }

    [Fact]
    public async Task A_custom_person_comes_from_the_custom_parameters()
    {
        JsonObject token = await Rp.IdTokenAsync(mock, Hint(
            PersonIds.Custom,
            (MockParameterNames.CustomGivenName, "Wim"),
            (MockParameterNames.CustomFamilyName, "Delvaux"),
            (MockParameterNames.CustomBirthdate, "1970-02-02"),
            (MockParameterNames.CustomGender, Genders.Male)));

        Assert.Equal("Wim Delvaux", token[ClaimNames.Name]!.GetValue<string>());
        Assert.Equal("1970-02-02", token[ClaimNames.Birthdate]!.GetValue<string>());

        // Fixed on purpose: the same custom person must keep the same subject.
        Assert.Equal("c5fac39000bcfa72c09b045e9447a0cd", token[ClaimNames.Subject]!.GetValue<string>());
    }

    [Fact]
    public async Task Broken_persons_are_returned_broken()
    {
        JsonObject b05 = await Rp.IdTokenAsync(mock, Hint("b05"));
        JsonObject b01 = await Rp.IdTokenAsync(mock, Hint("b01"));
        JsonObject b09 = await Rp.IdTokenAsync(mock, Hint("b09"));

        Assert.Equal(JsonValueKind.Number, b05[ClaimNames.Birthdate]!.GetValueKind());
        Assert.False(b01.ContainsKey(ClaimNames.Birthdate));
        Assert.Equal("<script>alert('xss')</script>", b09[ClaimNames.FamilyName]!.GetValue<string>());
    }

    [Fact]
    public async Task Age_placeholders_stay_correct_over_time()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        JsonObject p08 = await Rp.IdTokenAsync(mock, Hint("p08"));
        JsonObject p16 = await Rp.IdTokenAsync(mock, Hint("p16"));

        DateOnly minor = DateOnly.ParseExact(p08[ClaimNames.Birthdate]!.GetValue<string>(), PersonFile.DateFormat, CultureInfo.InvariantCulture);
        Assert.Equal(17, AgeOn(minor, today));
        Assert.Equal(
            today.AddYears(-18).ToString(PersonFile.DateFormat, CultureInfo.InvariantCulture),
            p16[ClaimNames.Birthdate]!.GetValue<string>());
    }

    [Fact]
    public async Task The_sign_in_page_lists_every_person_and_encodes_their_data()
    {
        HttpResponseMessage response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>()));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PersonCount, html.Split(PersonButton).Length - 1);
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("Françoise Lefèvre", html, StringComparison.Ordinal);
        Assert.Contains("Role: Curator", html, StringComparison.Ordinal);
        Assert.Contains("default-src 'none'", response.Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choosing_a_person_on_the_page_completes_the_sign_in()
    {
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.ClientId] = TestValues.ClientId,
            [OidcParameterNames.RedirectUri] = TestValues.RedirectUri,
            [OidcParameterNames.ResponseType] = ProtocolValues.ResponseTypeCode,
            [OidcParameterNames.Scope] = TestValues.ScopeOpenIdProfile,
            [OidcParameterNames.State] = TestValues.State,
            [MockParameterNames.Method] = SignInMethodValues.Eid,
            [MockParameterNames.Person] = "p03",
        };

        Dictionary<string, string> query = Rp.RedirectQuery(await mock.PostAsync(EndpointPaths.AuthorizeComplete, new FormUrlEncodedContent(form)));
        JsonNode tokens = JsonNode.Parse(await (await Rp.RedeemAsync(mock, query[OidcParameterNames.Code])).Content.ReadAsStringAsync())!;
        JsonObject token = await Rp.ValidateIdTokenAsync(mock, tokens[OidcParameterNames.IdToken]!.GetValue<string>());

        Assert.Equal(PersonCatalog.SubjectFor(SignInMethod.Eid, "p03"), token[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal("Marie-Claire", token[ClaimNames.GivenName]!.GetValue<string>());
    }

    [Fact]
    public async Task Choosing_a_person_with_form_post_returns_a_self_posting_form()
    {
        Dictionary<string, string> form = PageForm(
            (OidcParameterNames.ResponseMode, ProtocolValues.ResponseModeFormPost),
            (MockParameterNames.Person, "p03"));

        HttpResponseMessage response = await mock.PostAsync(EndpointPaths.AuthorizeComplete, new FormUrlEncodedContent(form));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"action=\"{TestValues.RedirectUri}\"", html, StringComparison.Ordinal);
        Assert.Contains($"name=\"{OidcParameterNames.Code}\"", html, StringComparison.Ordinal);
        Assert.Contains("script-src 'nonce-", response.Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Completing_without_a_person_shows_an_error_page()
    {
        HttpResponseMessage response = await mock.PostAsync(EndpointPaths.AuthorizeComplete, new FormUrlEncodedContent(PageForm()));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Contains(Messages.NoPersonTitle, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_form_posted_authorization_request_shows_the_sign_in_page()
    {
        HttpResponseMessage response = await mock.PostAsync(EndpointPaths.Authorize, new FormUrlEncodedContent(PageForm()));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PersonCount, html.Split(PersonButton).Length - 1);
        Assert.Contains($"name=\"{OidcParameterNames.State}\" value=\"{TestValues.State}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancel_returns_access_denied()
    {
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.ClientId] = TestValues.ClientId,
            [OidcParameterNames.RedirectUri] = TestValues.RedirectUri,
            [OidcParameterNames.ResponseType] = ProtocolValues.ResponseTypeCode,
            [OidcParameterNames.Scope] = ScopeNames.OpenId,
            [MockParameterNames.Person] = PersonIds.Cancel,
        };

        Dictionary<string, string> query = Rp.RedirectQuery(await mock.PostAsync(EndpointPaths.AuthorizeComplete, new FormUrlEncodedContent(form)));

        Assert.Equal(OAuthErrors.AccessDenied, query[OidcParameterNames.Error]);
    }

    /// <summary>The fields the sign-in page posts back: the original request plus the given extra fields.</summary>
    private static Dictionary<string, string> PageForm(params (string Name, string Value)[] extra)
    {
        Dictionary<string, string> form = new()
        {
            [OidcParameterNames.ClientId] = TestValues.ClientId,
            [OidcParameterNames.RedirectUri] = TestValues.RedirectUri,
            [OidcParameterNames.ResponseType] = ProtocolValues.ResponseTypeCode,
            [OidcParameterNames.Scope] = TestValues.ScopeOpenIdProfile,
            [OidcParameterNames.State] = TestValues.State,
        };
        foreach ((string name, string value) in extra)
        {
            form[name] = value;
        }

        return form;
    }

    private static Dictionary<string, string?> Hint(string personId, params (string Name, string Value)[] extra)
    {
        Dictionary<string, string?> values = new() { [OidcParameterNames.LoginHint] = personId };
        foreach ((string name, string value) in extra)
        {
            values[name] = value;
        }

        return values;
    }

    private static int AgeOn(DateOnly birth, DateOnly day) =>
        day.Year - birth.Year - (day < birth.AddYears(day.Year - birth.Year) ? 1 : 0);
}
