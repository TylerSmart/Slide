using System.Security.Claims;
using App.Core.Interfaces;

namespace App.API.Authentication;

public sealed class HttpContextUserContext(IHttpContextAccessor httpContextAccessor) : IUserContext
{
    public string UserId
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            var userId =
                user?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user?.FindFirst("sub")?.Value;

            return userId
                ?? McpUserContextAccessor.CurrentUserId
                ?? throw new InvalidOperationException("User is not authenticated.");
        }
    }

    public string? ClientAttribution =>
        httpContextAccessor.HttpContext?.User?.FindFirst("client_attribution")?.Value;

    public IReadOnlySet<string>? TokenScopes
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            var tokenType = user?.FindFirst("token_type")?.Value;
            if (
                !string.Equals(tokenType, "pat", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(tokenType, "mcp_oauth", StringComparison.OrdinalIgnoreCase)
            )
            {
                return null;
            }

            var rawScope = user?.FindFirst("scope")?.Value;
            if (string.IsNullOrWhiteSpace(rawScope))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            return rawScope
                .Split(
                    [' ', ','],
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
    }

    public IReadOnlySet<Guid>? AllowedBoardIds
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.User?.FindFirst("allowed_board_ids")?.Value;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var set = new HashSet<Guid>();
            foreach (
                var part in raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            )
            {
                if (Guid.TryParse(part, out var id) && id != Guid.Empty)
                {
                    set.Add(id);
                }
            }

            return set.Count > 0 ? set : null;
        }
    }
}
