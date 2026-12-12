namespace BelgianOidcMock.Pages;

using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Components;

/// <summary>The access gate's password form.</summary>
public sealed partial class AccessPage
{
    /// <summary>Where to continue after a correct password: a local URL.</summary>
    [Parameter]
    [EditorRequired]
    public string ReturnUrl { get; set; } = string.Empty;

    [Parameter]
    public string? Error { get; set; }

    [Inject]
    private IHttpContextAccessor HttpContextAccessor { get; set; } = default!;

    private string ActionUrl => HttpContextAccessor.HttpContext?.Request.PathBase.Value + EndpointPaths.Access;
}
