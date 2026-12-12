using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using BelgianOidcMock.Persons;

namespace BelgianOidcMock.Tests;

public sealed class OidcFlowTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private readonly HttpClient mock = factory.CreateMockClient();

    [Fact]
    public async Task Discovery_describes_the_endpoints()
    {
        var discovery = JsonNode.Parse(await mock.GetStringAsync("/.well-known/openid-configuration"))!;

        Assert.Equal(MockFactory.Issuer, discovery["issuer"]!.GetValue<string>());
        Assert.Equal($"{MockFactory.Issuer}/authorize", discovery["authorization_endpoint"]!.GetValue<string>());
        Assert.Equal($"{MockFactory.Issuer}/token", discovery["token_endpoint"]!.GetValue<string>());
        Assert.Equal($"{MockFactory.Issuer}/jwks", discovery["jwks_uri"]!.GetValue<string>());
        Assert.Contains("gender", discovery["claims_supported"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task Login_hint_returns_the_six_person_claims_in_a_signed_id_token()
    {
        var token = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p02" });

        Assert.Equal(PersonCatalog.SubjectFor("itsme", "p02"), token["sub"]!.GetValue<string>());
        Assert.Equal("Françoise Lefèvre", token["name"]!.GetValue<string>());
        Assert.Equal("Françoise", token["given_name"]!.GetValue<string>());
        Assert.Equal("Lefèvre", token["family_name"]!.GetValue<string>());
        Assert.Equal("1962-11-03", token["birthdate"]!.GetValue<string>());
        Assert.Equal("female", token["gender"]!.GetValue<string>());
        Assert.Equal("itsme", token["acr"]!.GetValue<string>());
        Assert.Equal("nonce-456", token["nonce"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_same_person_gets_another_stable_subject_per_method()
    {
        var itsme = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p11" });
        var eid = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p11", ["acr_values"] = "eid" });
        var again = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "P11", ["acr_values"] = "eid" });

        Assert.NotEqual(itsme["sub"]!.GetValue<string>(), eid["sub"]!.GetValue<string>());
        Assert.Equal(eid["sub"]!.GetValue<string>(), again["sub"]!.GetValue<string>());
        Assert.Equal("eid", eid["acr"]!.GetValue<string>());
    }

    [Fact]
    public async Task Without_profile_scope_only_the_subject_is_returned()
    {
        var token = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p01", ["scope"] = "openid" });

        Assert.NotNull(token["sub"]);
        Assert.Null(token["name"]);
        Assert.Null(token["birthdate"]);
    }

    [Fact]
    public async Task Userinfo_returns_the_same_claims_for_the_access_token()
    {
        var code = await Rp.CodeAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p14" });
        var tokens = JsonNode.Parse(await (await Rp.RedeemAsync(mock, code)).Content.ReadAsStringAsync())!;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/userinfo");
        request.Headers.Authorization = Rp.Bearer(tokens["access_token"]!.GetValue<string>());
        var response = await mock.SendAsync(request);
        var userinfo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PersonCatalog.SubjectFor("itsme", "p14"), userinfo["sub"]!.GetValue<string>());
        Assert.Equal("El Amrani", userinfo["family_name"]!.GetValue<string>());
        Assert.Equal("male", userinfo["gender"]!.GetValue<string>());
    }

    [Fact]
    public async Task Userinfo_refuses_a_missing_or_forged_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await mock.GetAsync("/userinfo")).StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/userinfo");
        request.Headers.Authorization = Rp.Bearer("eyJhbGciOiJub25lIn0.eyJzdWIiOiJ4In0.");
        Assert.Equal(HttpStatusCode.Unauthorized, (await mock.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task A_code_can_be_used_once()
    {
        var code = await Rp.CodeAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p01" });

        Assert.Equal(HttpStatusCode.OK, (await Rp.RedeemAsync(mock, code)).StatusCode);
        var second = await Rp.RedeemAsync(mock, code);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("invalid_grant", await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Wrong_client_secret_is_refused()
    {
        var code = await Rp.CodeAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p01" });

        var response = await Rp.RedeemAsync(mock, code, secret: "wrong");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("invalid_client", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pkce_verifier_must_match()
    {
        var (verifier, challenge) = Rp.Pkce();
        var pkce = new Dictionary<string, string?> { ["login_hint"] = "p01", ["code_challenge"] = challenge, ["code_challenge_method"] = "S256" };

        var wrong = await Rp.RedeemAsync(mock, await Rp.CodeAsync(mock, pkce), verifier: "not-the-verifier");
        var right = await Rp.RedeemAsync(mock, await Rp.CodeAsync(mock, pkce), verifier: verifier);

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
    }

    [Fact]
    public async Task Public_client_must_use_pkce_and_may_use_a_wildcard_port()
    {
        var withoutPkce = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(
            new Dictionary<string, string?> { ["login_hint"] = "p01" }, MockFactory.PublicClientId, MockFactory.PublicRedirectUri)));
        Assert.Equal("invalid_request", withoutPkce["error"]);

        var (verifier, challenge) = Rp.Pkce();
        var query = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(
            new Dictionary<string, string?> { ["login_hint"] = "p01", ["code_challenge"] = challenge, ["code_challenge_method"] = "S256" },
            MockFactory.PublicClientId,
            MockFactory.PublicRedirectUri)));
        var response = await Rp.RedeemAsync(mock, query["code"], verifier, MockFactory.PublicClientId, secret: null, MockFactory.PublicRedirectUri);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.test/signin-oidc")]
    [InlineData("https://app.test/signin-oidc?x=1")]
    [InlineData("http://localhost:@evil.test/callback")]
    public async Task Unregistered_redirect_uri_shows_an_error_page_and_never_redirects(string redirectUri)
    {
        var clientId = redirectUri.Contains("localhost") ? MockFactory.PublicClientId : MockFactory.ClientId;
        var response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?> { ["login_hint"] = "p01" }, clientId, redirectUri));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Unknown_client_shows_an_error_page()
    {
        var response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>(), clientId: "nobody"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Form_post_returns_a_self_posting_form()
    {
        var response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?> { ["login_hint"] = "p01", ["response_mode"] = "form_post" }));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"action=\"{MockFactory.RedirectUri}\"", html);
        Assert.Contains("name=\"code\"", html);
        Assert.Contains("name=\"state\" value=\"state-123\"", html);
    }

    [Fact]
    public async Task Mock_error_is_returned_to_the_client()
    {
        var query = Rp.RedirectQuery(await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?> { ["mock_error"] = "access_denied" })));

        Assert.Equal("access_denied", query["error"]);
        Assert.Equal("state-123", query["state"]);
    }

    [Fact]
    public async Task Claims_can_be_overridden_and_omitted()
    {
        var token = await Rp.IdTokenAsync(mock, new Dictionary<string, string?>
        {
            ["login_hint"] = "p01",
            ["mock_given_name"] = "Anneleen",
            ["mock_birthdate"] = "2001-01-31",
            ["mock_omit"] = "gender",
        });

        Assert.Equal("Anneleen", token["given_name"]!.GetValue<string>());
        Assert.Equal("Anneleen Peeters", token["name"]!.GetValue<string>());
        Assert.Equal("2001-01-31", token["birthdate"]!.GetValue<string>());
        Assert.Null(token["gender"]);
    }

    [Fact]
    public async Task A_custom_person_comes_from_the_custom_parameters()
    {
        var token = await Rp.IdTokenAsync(mock, new Dictionary<string, string?>
        {
            ["login_hint"] = "custom",
            ["custom_given_name"] = "Wim",
            ["custom_family_name"] = "Delvaux",
            ["custom_birthdate"] = "1970-02-02",
            ["custom_gender"] = "male",
        });

        Assert.Equal("Wim Delvaux", token["name"]!.GetValue<string>());
        Assert.Equal("1970-02-02", token["birthdate"]!.GetValue<string>());
    }

    [Fact]
    public async Task Broken_persons_are_returned_broken()
    {
        var b05 = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "b05" });
        var b01 = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "b01" });
        var b09 = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "b09" });

        Assert.Equal(System.Text.Json.JsonValueKind.Number, b05["birthdate"]!.GetValueKind());
        Assert.False(b01.ContainsKey("birthdate"));
        Assert.Equal("<script>alert('xss')</script>", b09["family_name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Age_placeholders_stay_correct_over_time()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var p08 = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p08" });
        var p16 = await Rp.IdTokenAsync(mock, new Dictionary<string, string?> { ["login_hint"] = "p16" });

        var minor = DateOnly.ParseExact(p08["birthdate"]!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(17, AgeOn(minor, today));
        Assert.Equal(today.AddYears(-18).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), p16["birthdate"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_sign_in_page_lists_every_person_and_encodes_their_data()
    {
        var response = await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>()));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(30, html.Split("class=\"person\"").Length - 1);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("Françoise Lefèvre", html);
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Choosing_a_person_on_the_page_completes_the_sign_in()
    {
        var form = new Dictionary<string, string>
        {
            ["client_id"] = MockFactory.ClientId,
            ["redirect_uri"] = MockFactory.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid profile",
            ["state"] = "state-123",
            ["mock_method"] = "eid",
            ["mock_person"] = "p03",
        };

        var query = Rp.RedirectQuery(await mock.PostAsync("/authorize/complete", new FormUrlEncodedContent(form)));
        var tokens = JsonNode.Parse(await (await Rp.RedeemAsync(mock, query["code"])).Content.ReadAsStringAsync())!;
        var token = await Rp.ValidateIdTokenAsync(mock, tokens["id_token"]!.GetValue<string>());

        Assert.Equal(PersonCatalog.SubjectFor("eid", "p03"), token["sub"]!.GetValue<string>());
        Assert.Equal("Marie-Claire", token["given_name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Cancel_returns_access_denied()
    {
        var form = new Dictionary<string, string>
        {
            ["client_id"] = MockFactory.ClientId,
            ["redirect_uri"] = MockFactory.RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid",
            ["mock_person"] = "cancel",
        };

        var query = Rp.RedirectQuery(await mock.PostAsync("/authorize/complete", new FormUrlEncodedContent(form)));

        Assert.Equal("access_denied", query["error"]);
    }

    private static int AgeOn(DateOnly birth, DateOnly day) =>
        day.Year - birth.Year - (day < birth.AddYears(day.Year - birth.Year) ? 1 : 0);
}
