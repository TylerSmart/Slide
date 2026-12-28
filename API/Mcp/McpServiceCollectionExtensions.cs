using ModelContextProtocol.Protocol;

namespace App.API.Mcp;

public static class McpServiceCollectionExtensions
{
    public static IServiceCollection AddAppMcpServer(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var appName = configuration["App:Name"] ?? "App";
        services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation
                {
                    Name = $"{appName} MCP Server",
                    Version = "2.0.0",
                };
            })
            .WithHttpTransport(options =>
            {
                options.Stateless = true;
            })
            .WithTools<BoardMcpTools>(McpToolResultHelper.SerializerOptions)
            .WithTools<CardMcpTools>(McpToolResultHelper.SerializerOptions)
            .WithTools<WorkflowMcpTools>(McpToolResultHelper.SerializerOptions)
            .WithTools<WorkspaceAnalyticsMcpTools>(McpToolResultHelper.SerializerOptions)
            .WithPrompts<SlideMcpPrompts>(McpToolResultHelper.SerializerOptions)
            .WithResources<SlideMcpResources>();

        return services;
    }
}
