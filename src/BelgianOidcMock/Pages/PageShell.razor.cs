namespace BelgianOidcMock.Pages;

using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Components;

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

    private string StylesheetUrl => HttpContextAccessor.HttpContext?.Request.PathBase.Value + EndpointPaths.Stylesheet;
}
