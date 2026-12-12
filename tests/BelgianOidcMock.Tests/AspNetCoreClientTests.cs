using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BelgianOidcMock.Persons;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BelgianOidcMock.Tests;

/// <summary>
/// Signs in to a real ASP.NET Core app that uses the stock OpenID Connect handler, against the mock:
/// discovery, form_post, PKCE, nonce, token, ID token validation and userinfo, as a real client does them.
/// </summary>
public sealed partial class AspNetCoreClientTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private static readonly Uri AppBase = new("https://app.test");

    [Theory]
    [InlineData("itsme")]
    [InlineData("eid")]
    public async Task The_stock_OpenIdConnect_handler_signs_in_a_test_person(string method)
    {
        await using var app = await StartClientAppAsync(loginHint: "p17", method);
        var browser = new Browser(app.GetTestClient(), factory.CreateMockClient());

        var me = await browser.GetAsync(new Uri(AppBase, "/me"));
        var claims = JsonNode.Parse(await me.Content.ReadAsStringAsync())!.AsObject();

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(PersonCatalog.SubjectFor(method, "p17"), claims["sub"]!.GetValue<string>());
        Assert.Equal("Wout Van der Meulen-Claes", claims["name"]!.GetValue<string>());
        Assert.Equal("Wout", claims["given_name"]!.GetValue<string>());
        Assert.Equal("Van der Meulen-Claes", claims["family_name"]!.GetValue<string>());
        Assert.Equal("1987-11-11", claims["birthdate"]!.GetValue<string>());
        Assert.Equal("male", claims["gender"]!.GetValue<string>());
        Assert.Equal(method, claims["acr"]!.GetValue<string>());
    }

    private async Task<WebApplication> StartClientAppAsync(string loginHint, string method)
    {
        var builder = WebApplication.CreateBuilder();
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
                options.Authority = MockFactory.Issuer;
                options.ClientId = MockFactory.ClientId;
                options.ClientSecret = MockFactory.ClientSecret;
                options.ResponseType = "code";
                options.UsePkce = true;
                options.Scope.Add("profile");
                options.MapInboundClaims = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.ClaimActions.MapUniqueJsonKey("birthdate", "birthdate");
                options.ClaimActions.MapUniqueJsonKey("gender", "gender");
                options.ClaimActions.Remove("acr"); // the handler drops acr by default; keep it to know itsme from eid
                options.BackchannelHttpHandler = factory.Server.CreateHandler();
                options.Events.OnRedirectToIdentityProvider = context =>
                {
                    context.ProtocolMessage.LoginHint = loginHint;
                    context.ProtocolMessage.AcrValues = method;
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/me", (ClaimsPrincipal user) => Results.Json(user.Claims
            .GroupBy(c => c.Type)
            .ToDictionary(g => g.Key, g => g.First().Value))).RequireAuthorization();

        await app.StartAsync();
        return app;
    }

    /// <summary>
    /// Just enough of a browser: follows redirects between the app and the mock, keeps cookies, and
    /// submits the mock's form_post page.
    /// </summary>
    private sealed partial class Browser(HttpClient app, HttpClient mock)
    {
        private readonly CookieContainer cookies = new();

        public async Task<HttpResponseMessage> GetAsync(Uri url) => await FollowAsync(new HttpRequestMessage(HttpMethod.Get, url), 0);

        private async Task<HttpResponseMessage> FollowAsync(HttpRequestMessage request, int hops)
        {
            Assert.True(hops < 10, "Too many redirects.");
            var url = request.RequestUri!;
            var isApp = url.Host == AppBase.Host;
            if (isApp && cookies.GetCookieHeader(url) is { Length: > 0 } header)
            {
                request.Headers.Add("Cookie", header);
            }

            var response = await (isApp ? app : mock).SendAsync(request);
            if (isApp && response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                foreach (var setCookie in setCookies)
                {
                    cookies.SetCookies(url, setCookie);
                }
            }

            if (response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found)
            {
                return await FollowAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(url, response.Headers.Location!)), hops + 1);
            }

            var body = response.Content.Headers.ContentType?.MediaType == "text/html" ? await response.Content.ReadAsStringAsync() : "";
            if (!isApp && FormAction().Match(body) is { Success: true } form)
            {
                var fields = HiddenField().Matches(body).ToDictionary(m => WebUtility.HtmlDecode(m.Groups[1].Value), m => WebUtility.HtmlDecode(m.Groups[2].Value));
                var post = new HttpRequestMessage(HttpMethod.Post, WebUtility.HtmlDecode(form.Groups[1].Value)) { Content = new FormUrlEncodedContent(fields) };
                return await FollowAsync(post, hops + 1);
            }

            return response;
        }

        [GeneratedRegex("<form method=\"post\" action=\"([^\"]+)\">")]
        private static partial Regex FormAction();

        [GeneratedRegex("<input type=\"hidden\" name=\"([^\"]*)\" value=\"([^\"]*)\"\\s*/?>")]
        private static partial Regex HiddenField();
    }
}
