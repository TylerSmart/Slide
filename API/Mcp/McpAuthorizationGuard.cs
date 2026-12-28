using App.Core.Exceptions;
using App.Core.Interfaces;

namespace App.API.Mcp;

public static class McpAuthorizationGuard
{
    public static void RequireWriteScope(IUserContext userContext)
    {
        var scopes = userContext.TokenScopes;
        if (scopes is null)
        {
            return;
        }

        if (
            scopes.Contains("write")
            || scopes.Contains("admin")
            || scopes.Contains("*")
            || scopes.Contains("mcp:tools")
        )
        {
            return;
        }

        throw new ForbiddenException("This token does not have 'write' scope.");
    }

    public static void RequireBoardAllowed(IUserContext userContext, Guid boardId)
    {
        var allowed = userContext.AllowedBoardIds;
        if (allowed is null || allowed.Count == 0 || allowed.Contains(boardId))
        {
            return;
        }

        throw new ForbiddenException($"This token is not authorized to access board '{boardId}'.");
    }

    public static IReadOnlyList<T> FilterAllowedBoards<T>(
        IUserContext userContext,
        IEnumerable<T> items,
        Func<T, Guid> boardIdSelector
    )
    {
        var allowed = userContext.AllowedBoardIds;
        if (allowed is null || allowed.Count == 0)
        {
            return items is IReadOnlyList<T> list ? list : items.ToList();
        }

        return items.Where(item => allowed.Contains(boardIdSelector(item))).ToList();
    }
}
