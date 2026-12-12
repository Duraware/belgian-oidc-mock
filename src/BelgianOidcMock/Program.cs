namespace BelgianOidcMock;

using BelgianOidcMock.Startup;

/// <summary>
/// The entry point. Public, because the integration tests host the app through
/// <c>WebApplicationFactory&lt;Program&gt;</c>, whose type argument must be visible to the tests' public classes.
/// </summary>
public sealed class Program
{
    private Program()
    {
    }

    public static void Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
        builder.AddMockServices();

        WebApplication app = builder.Build();
        app.UseMock();
        app.Run();
    }
}
