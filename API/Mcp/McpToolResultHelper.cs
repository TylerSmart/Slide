using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using App.API.Authentication;
using App.Core.Exceptions;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace App.API.Mcp;

public static class McpToolResultHelper
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: true) },
    };

    public static string Serialize(object? payload) =>
        payload is null ? "{}" : JsonSerializer.Serialize(payload, SerializerOptions);

    public static Task<CallToolResult> ExecuteAsync(Func<Task<object?>> action) =>
        ExecuteAsync(user: null, action);

    public static async Task<CallToolResult> ExecuteAsync(
        ClaimsPrincipal? user,
        Func<Task<object?>> action
    )
    {
        string? userId =
            user?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user?.FindFirst("sub")?.Value;

        IDisposable? scope = null;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            scope = McpUserContextAccessor.BeginScope(userId);
        }

        try
        {
            var payload = await action();
            var json = Serialize(payload);
            return new CallToolResult
            {
                IsError = false,
                Content = [new TextContentBlock { Text = json }],
            };
        }
        catch (DomainValidationException ex)
        {
            return Error(ex.Message);
        }
        catch (NotFoundException ex)
        {
            return Error(ex.Message);
        }
        catch (ConflictException ex)
        {
            return Error(ex.Message);
        }
        catch (ForbiddenException ex)
        {
            return Error(ex.Message);
        }
        catch (Exception ex)
        {
            return Error($"An error occurred executing the tool: {ex.Message}");
        }
        finally
        {
            scope?.Dispose();
        }
    }

    public static async Task<T> ExecuteProtocolAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (DomainValidationException ex)
        {
            throw new McpException(ex.Message);
        }
        catch (NotFoundException ex)
        {
            throw new McpException(ex.Message);
        }
        catch (ConflictException ex)
        {
            throw new McpException(ex.Message);
        }
        catch (ForbiddenException ex)
        {
            throw new McpException(ex.Message);
        }
    }

    public static CallToolResult Error(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
}
