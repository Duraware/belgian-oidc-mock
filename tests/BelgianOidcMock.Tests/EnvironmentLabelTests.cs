namespace BelgianOidcMock.Tests;

using System.Net;
using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

/// <summary>The optional environment banner (<c>Mock:EnvironmentLabel</c>).</summary>
public sealed class EnvironmentLabelTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const string BannerMarkup = "class=\"banner environment\"";

    [Fact]
    public async Task Without_a_label_there_is_no_banner()
    {
        string home = await factory.CreateMockClient().GetStringAsync(EndpointPaths.Home);

        Assert.DoesNotContain(BannerMarkup, home, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_label_is_shown_on_every_page()
    {
        await using WebApplicationFactory<Program> labelled = Labelled("TST test identities");
        HttpClient mock = Client(labelled);

        string home = await mock.GetStringAsync(EndpointPaths.Home);
        string signIn = await mock.GetStringAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>()));
        string error = await (await mock.GetAsync(Rp.AuthorizeUrl(new Dictionary<string, string?>(), clientId: "nobody"))).Content.ReadAsStringAsync();
        string signedOut = await mock.GetStringAsync(EndpointPaths.EndSession);

        foreach (string page in new[] { home, signIn, error, signedOut })
        {
            Assert.Contains("<div class=\"banner environment\">TST test identities</div>", page, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Markup_in_the_label_is_shown_as_text()
    {
        await using WebApplicationFactory<Program> labelled = Labelled("<script>alert(1)</script> & <b>TST</b>");
        HttpResponseMessage response = await Client(labelled).GetAsync(EndpointPaths.Home);
        string home = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; &lt;b&gt;TST&lt;/b&gt;", home, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", home, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>TST</b>", home, StringComparison.Ordinal);
    }

    private static HttpClient Client(WebApplicationFactory<Program> labelled) =>
        labelled.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri(TestValues.Issuer) });

    private WebApplicationFactory<Program> Labelled(string label) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { [TestValues.EnvironmentLabelSetting] = label })));
}
