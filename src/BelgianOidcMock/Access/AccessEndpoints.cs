namespace BelgianOidcMock.Access;

using System.Threading.RateLimiting;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Pages;

/// <summary>The access gate's middleware, its password page and the rate limit on password attempts.</summary>
internal static class AccessEndpoints
{
    public static IServiceCollection AddAccessGate(this IServiceCollection services)
    {
        services.AddSingleton<AccessGate>();
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(AccessGateValues.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? AccessGateValues.UnknownClient,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = AccessGateValues.AttemptsPerWindow,
                    Window = TimeSpan.FromSeconds(AccessGateValues.WindowSeconds),
                    QueueLimit = 0,
                }));
            limiter.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.ContentType = HttpValues.TextContentType;
                return new ValueTask(context.HttpContext.Response.WriteAsync(Messages.AccessTooManyAttempts));
            };
        });
        return services;
    }

    /// <summary>Serves the password page instead of a gated page until the visitor has access. Does nothing without a password.</summary>
    public static WebApplication UseAccessGate(this WebApplication app)
    {
        app.UseRateLimiter();
        app.Use(async (http, next) =>
        {
            AccessGate gate = http.RequestServices.GetRequiredService<AccessGate>();
            if (!gate.IsEnabled || !AccessGate.IsGated(http.Request.Path) || gate.HasAccess(http))
            {
                await next(http);
                return;
            }

            string returnUrl = await AccessGate.ReturnUrlForAsync(http.Request);
            await PasswordPage(http, returnUrl, null).ExecuteAsync(http);
        });
        return app;
    }

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(EndpointPaths.Access, Show);
        app.MapPost(EndpointPaths.Access, SubmitAsync).RequireRateLimiting(AccessGateValues.RateLimitPolicy);
        return app;
    }

    private static IResult Show(HttpContext http, AccessGate gate)
    {
        if (!gate.IsEnabled)
        {
            return Results.NotFound();
        }

        string returnUrl = AccessGate.SafeReturnUrl(http.Request.Query[AccessGateValues.ReturnUrlField], http.Request.PathBase);
        return PasswordPage(http, returnUrl, null);
    }

    /// <summary>Checks the password, from the form body only: a password in a URL would end up in logs.</summary>
    private static async Task<IResult> SubmitAsync(HttpContext http, AccessGate gate, ILoggerFactory loggers)
    {
        if (!gate.IsEnabled)
        {
            return Results.NotFound();
        }

        IFormCollection? form = http.Request.HasFormContentType ? await http.Request.ReadFormAsync() : null;
        string returnUrl = AccessGate.SafeReturnUrl(form?[AccessGateValues.ReturnUrlField], http.Request.PathBase);
        if (!gate.PasswordMatches(form?[AccessGateValues.PasswordField]))
        {
            loggers.CreateLogger(typeof(AccessEndpoints)).LogWarning(Messages.LogWrongAccessPassword);
            return PasswordPage(http, returnUrl, Messages.AccessWrongPassword);
        }

        gate.GrantAccess(http);
        http.Response.Headers.CacheControl = HttpValues.NoStore;
        return Results.Redirect(returnUrl);
    }

    private static IResult PasswordPage(HttpContext http, string returnUrl, string? error) =>
        PageResults.Page<AccessPage>(
            http,
            new Dictionary<string, object?> { [nameof(AccessPage.ReturnUrl)] = returnUrl, [nameof(AccessPage.Error)] = error },
            StatusCodes.Status401Unauthorized);
}
