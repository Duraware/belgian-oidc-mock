namespace BelgianOidcMock.Tests;

using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Persons;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Signs in to a real ASP.NET Core app that uses the stock OpenID Connect handler, against the mock:
/// discovery, form_post, PKCE, nonce, token, ID token validation and userinfo, as a real client does them.
/// </summary>
public sealed class AspNetCoreClientTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const string PersonId = "p17";
    private const string MePath = "/me";
    private const string SignOutPath = "/signout";
    private const string SignedOutPath = "/signed-out";
    private const string SignedOutText = "signed out of the app";

    private static readonly Uri AppBase = new(TestValues.AppBase);

    [Theory]
    [InlineData(SignInMethod.Itsme)]
    [InlineData(SignInMethod.Eid)]
    public async Task The_stock_OpenIdConnect_handler_signs_in_a_test_person(SignInMethod method)
    {
        await using WebApplication app = await StartClientAppAsync(PersonId, method);
        Browser browser = new(app.GetTestClient(), factory.CreateMockClient());

        HttpResponseMessage me = await browser.GetAsync(new Uri(AppBase, MePath));
        JsonObject claims = JsonNode.Parse(await me.Content.ReadAsStringAsync())!.AsObject();

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(PersonCatalog.SubjectFor(method, PersonId), claims[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal("Wout Van der Meulen-Claes", claims[ClaimNames.Name]!.GetValue<string>());
        Assert.Equal("Wout", claims[ClaimNames.GivenName]!.GetValue<string>());
        Assert.Equal("Van der Meulen-Claes", claims[ClaimNames.FamilyName]!.GetValue<string>());
        Assert.Equal("1987-11-11", claims[ClaimNames.Birthdate]!.GetValue<string>());
        Assert.Equal(Genders.Male, claims[ClaimNames.Gender]!.GetValue<string>());
        Assert.Equal(method.ToValue(), claims[ClaimNames.AuthenticationContext]!.GetValue<string>());
    }

    [Fact]
    public async Task The_stock_OpenIdConnect_handler_signs_out_through_the_end_session_endpoint()
    {
        await using WebApplication app = await StartClientAppAsync(PersonId, SignInMethod.Itsme);
        Browser browser = new(app.GetTestClient(), factory.CreateMockClient());
        HttpResponseMessage me = await browser.GetAsync(new Uri(AppBase, MePath));
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        // The handler sends id_token_hint, post_logout_redirect_uri and state; the mock sends the browser back to
        // the handler's signed-out callback, which checks the state and then goes to the app's own page.
        HttpResponseMessage signedOut = await browser.GetAsync(new Uri(AppBase, SignOutPath));

        Assert.Equal(HttpStatusCode.OK, signedOut.StatusCode);
        Assert.Equal(SignedOutText, await signedOut.Content.ReadAsStringAsync());
        Assert.Equal(SignedOutPath, signedOut.RequestMessage!.RequestUri!.AbsolutePath);
    }

    private async Task<WebApplication> StartClientAppAsync(string loginHint, SignInMethod method)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie()
            .AddOpenIdConnect(options =>
            {
                options.Authority = TestValues.Issuer;
                options.ClientId = TestValues.ClientId;
                options.ClientSecret = TestValues.ClientSecret;
                options.ResponseType = ProtocolValues.ResponseTypeCode;
                options.UsePkce = true;
                options.SaveTokens = true;
                options.Scope.Add(ScopeNames.Profile);
                options.MapInboundClaims = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.ClaimActions.MapUniqueJsonKey(ClaimNames.Birthdate, ClaimNames.Birthdate);
                options.ClaimActions.MapUniqueJsonKey(ClaimNames.Gender, ClaimNames.Gender);

                // The handler drops acr by default; keep it to know itsme from eid.
                options.ClaimActions.Remove(ClaimNames.AuthenticationContext);
                options.BackchannelHttpHandler = factory.Server.CreateHandler();
                options.Events.OnRedirectToIdentityProvider = context =>
                {
                    context.ProtocolMessage.LoginHint = loginHint;
                    context.ProtocolMessage.AcrValues = method.ToValue();
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();

        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet(MePath, (ClaimsPrincipal user) => Results.Json(user.Claims
            .GroupBy(claim => claim.Type)
            .ToDictionary(group => group.Key, group => group.First().Value))).RequireAuthorization();
        app.MapGet(SignOutPath, () => Results.SignOut(
            new AuthenticationProperties { RedirectUri = SignedOutPath },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));
        app.MapGet(SignedOutPath, () => Results.Text(SignedOutText));

        await app.StartAsync();
        return app;
    }
}
