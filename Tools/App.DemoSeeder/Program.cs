using App.Core.Authentication;
using App.Data;
using App.Data.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

return await DemoSeederCli.RunAsync(args);

internal static class DemoSeederCli
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (
            !TryParseArgs(
                args,
                out var connectionOverride,
                out var targetUser,
                out var reset,
                out var showHelp,
                out var error
            )
        )
        {
            Console.Error.WriteLine($"Error: {error}");
            PrintUsage();
            return 1;
        }

        if (showHelp)
        {
            PrintUsage();
            return 0;
        }

        string connectionString;
        try
        {
            connectionString = ResolveConnectionString(connectionOverride);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Configuration error: {ex.Message}");
            return 1;
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .Options;

        await using var dbContext = new AppDbContext(options);

        Console.WriteLine("Applying pending EF Core migrations...");
        await dbContext.Database.MigrateAsync();

        Console.WriteLine(
            reset
                ? "Resetting existing demo data and seeding fresh sample workspace..."
                : "Seeding Slide demo data (idempotent)..."
        );

        var result = await DemoDataSeeder.SeedAsync(
            dbContext,
            new PasswordHasher(),
            targetUser,
            reset
        );

        Console.WriteLine();
        if (result.SkippedAlreadySeeded)
        {
            Console.WriteLine("Demo data already exists; skipped duplicate board/card creation.");
            Console.WriteLine(
                "Pass --reset to delete existing DemoSeeder data and re-seed from scratch."
            );
            Console.WriteLine($"  Target user: {result.TargetUsername}");
            Console.WriteLine($"  Users created: {result.UsersCreated}");
        }
        else
        {
            Console.WriteLine("Slide demo workspace seeded successfully.");
            Console.WriteLine($"  Target user:           {result.TargetUsername}");
            Console.WriteLine($"  Users created:         {result.UsersCreated}");
            Console.WriteLine($"  Folders created:       {result.FoldersCreated}");
            Console.WriteLine($"  Boards created:        {result.BoardsCreated}");
            Console.WriteLine($"  Cards created:         {result.CardsCreated}");
            Console.WriteLine($"  Notifications created: {result.NotificationsCreated}");
        }

        Console.WriteLine();
        Console.WriteLine($"Demo team accounts (password: {DemoDataSeeder.DemoPassword}):");
        Console.WriteLine("  - maya.chen@slide.demo    (Staff Engineer)");
        Console.WriteLine("  - liam.patel@slide.demo   (Product Manager)");
        Console.WriteLine("  - sofia.rivera@slide.demo (Platform / SRE)");
        Console.WriteLine("  - marcus.brooks@slide.demo (Product Designer)");
        Console.WriteLine("  - priya.nair@slide.demo   (QA / Release Lead)");
        Console.WriteLine("  - owen.keller@slide.demo  (Backend Engineer)");

        if (result.PublicShareTokens.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Public share links:");
            foreach (var token in result.PublicShareTokens)
            {
                Console.WriteLine($"  - /share/{token}");
            }
        }

        return 0;
    }

    private static bool TryParseArgs(
        string[] args,
        out string? connection,
        out string? targetUser,
        out bool reset,
        out bool showHelp,
        out string? error
    )
    {
        connection = null;
        targetUser = null;
        reset = false;
        showHelp = false;
        error = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "-h" or "--help" or "/?")
            {
                showHelp = true;
                return true;
            }

            if (arg is "--reset" or "-r")
            {
                reset = true;
                continue;
            }

            if (arg is "--user" or "-u")
            {
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    error = $"Missing value after {arg}.";
                    return false;
                }

                targetUser = args[++i].Trim();
                continue;
            }

            if (arg.StartsWith("--user=", StringComparison.OrdinalIgnoreCase))
            {
                var value = arg["--user=".Length..].Trim();
                if (string.IsNullOrWhiteSpace(value))
                {
                    error = "Missing value for --user=.";
                    return false;
                }

                targetUser = value;
                continue;
            }

            if (arg is "--connection" or "-c")
            {
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    error = $"Missing value after {arg}.";
                    return false;
                }

                connection = args[++i].Trim();
                continue;
            }

            if (arg.StartsWith("--connection=", StringComparison.OrdinalIgnoreCase))
            {
                var value = arg["--connection=".Length..].Trim();
                if (string.IsNullOrWhiteSpace(value))
                {
                    error = "Missing value for --connection=.";
                    return false;
                }

                connection = value;
                continue;
            }

            error = $"Unknown argument '{arg}'.";
            return false;
        }

        return true;
    }

    private static string ResolveConnectionString(string? connectionOverride)
    {
        if (!string.IsNullOrWhiteSpace(connectionOverride))
        {
            return connectionOverride;
        }

        var apiPath = FindApiSettingsDirectory();
        var builder = new ConfigurationBuilder();
        if (apiPath is not null)
        {
            builder
                .SetBasePath(apiPath)
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddJsonFile("appsettings.Local.json", optional: true);
        }

        builder.AddEnvironmentVariables();
        var config = builder.Build();

        var candidates = new[]
        {
            config.GetConnectionString("DefaultConnection"),
            config["ConnectionString:DefaultConnection"],
        };

        foreach (var candidate in candidates)
        {
            if (
                !string.IsNullOrWhiteSpace(candidate)
                && !string.Equals(candidate, "REPLACE_ME", StringComparison.OrdinalIgnoreCase)
            )
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            "No SQL Server connection string found. Provide --connection, set ConnectionStrings__DefaultConnection, or configure API/appsettings.Development.json."
        );
    }

    private static string? FindApiSettingsDirectory()
    {
        var roots = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var start in roots)
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var apiDir = Path.Combine(dir.FullName, "API");
                if (File.Exists(Path.Combine(apiDir, "appsettings.json")))
                {
                    return apiDir;
                }

                var directAppsettings = Path.Combine(dir.FullName, "appsettings.json");
                if (
                    string.Equals(dir.Name, "API", StringComparison.OrdinalIgnoreCase)
                    && File.Exists(directAppsettings)
                )
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        return null;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: dotnet run --project Tools/App.DemoSeeder -- [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine(
            "  --user, -u <email|username>   Target primary user (defaults to first admin user)"
        );
        Console.WriteLine("  --connection, -c <connStr>    Override SQL Server connection string");
        Console.WriteLine(
            "  --reset, -r                   Remove previously seeded DemoSeeder data before seeding"
        );
        Console.WriteLine("  --help, -h                    Show this help text");
    }
}
