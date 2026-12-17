using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace App.API.IntegrationTests;

public class AppWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = "TestDb_" + Guid.NewGuid();
    private readonly string _uploadsPath = Path.Combine(
        Path.GetTempPath(),
        "Slide_ApiTests_Uploads_" + Guid.NewGuid().ToString("N")
    );

    public string UploadsPath => _uploadsPath;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_uploadsPath);
        builder.UseEnvironment("Testing");
        builder.UseSetting("UseInMemoryDatabase", "true");
        builder.UseSetting("InMemoryDatabaseName", _databaseName);
        builder.UseSetting("Storage:UploadsPath", _uploadsPath);
        builder.UseSetting("BackgroundWorkers:Enabled", "false");
        builder.UseSetting(
            "Authentication:Jwt:Secret",
            "Test_Secret_Key_For_App_Integration_Tests_12345!"
        );
        builder.UseSetting("Authentication:Jwt:Issuer", "App");
        builder.UseSetting("Authentication:Jwt:Audience", "App");
        builder.UseSetting("Authentication:Registration:Mode", "Open");
        builder.UseSetting("Authentication:Oidc:Enabled", "true");
        builder.UseSetting("Authentication:Oidc:ProviderName", "TestOIDC");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_uploadsPath))
        {
            try
            {
                Directory.Delete(_uploadsPath, recursive: true);
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
