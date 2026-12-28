namespace App.Core.Interfaces;

/// <summary>
/// Resolves the identity and optional token scoping of the caller making the current request.
/// </summary>
public interface IUserContext
{
    string UserId { get; }

    string? ClientAttribution => null;

    IReadOnlySet<string>? TokenScopes => null;

    IReadOnlySet<Guid>? AllowedBoardIds => null;
}
