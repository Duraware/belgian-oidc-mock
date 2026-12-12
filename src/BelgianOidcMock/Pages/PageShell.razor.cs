namespace BelgianOidcMock.Pages;

using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

/// <summary>The HTML document around every page.</summary>
public sealed partial class PageShell
{
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Inject]
    private IHttpContextAccessor HttpContextAccessor { get; set; } = default!;

    [Inject]
    private IOptions<MockOptions> Options { get; set; } = default!;

    /// <summary>The configured environment label, written as text (Razor encodes it).</summary>
    private string? EnvironmentLabel => string.IsNullOrWhiteSpace(Options.Value.EnvironmentLabel) ? null : Options.Value.EnvironmentLabel;

    private string StylesheetUrl => HttpContextAccessor.HttpContext?.Request.PathBase.Value + EndpointPaths.Stylesheet;
}
