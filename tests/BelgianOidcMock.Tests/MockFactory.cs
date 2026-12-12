namespace BelgianOidcMock.Tests;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

/// <summary>
/// Hosts the mock in memory, with a fixed issuer and two test clients. Public, because xUnit passes it to the
/// public test classes as a class fixture.
/// </summary>
public sealed class MockFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(TestValues.Environment);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [TestValues.IssuerSetting] = TestValues.Issuer,
            [TestValues.ClientsJsonSetting] = $$"""
                [
                  { "clientId": "{{TestValues.ClientId}}", "clientSecret": "{{TestValues.ClientSecret}}", "redirectUris": ["{{TestValues.RedirectUri}}"], "postLogoutRedirectUris": ["{{TestValues.PostLogoutRedirectUri}}"] },
                  { "clientId": "{{TestValues.PublicClientId}}", "redirectUris": ["{{TestValues.PublicRedirectPattern}}"] }
                ]
                """,
        }));
    }

    public HttpClient CreateMockClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri(TestValues.Issuer) });
}
