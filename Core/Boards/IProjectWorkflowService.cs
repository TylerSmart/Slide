namespace App.Core.Boards;

public interface IProjectWorkflowService
{
    Task<IReadOnlyList<WorkItemTypeDto>> ListWorkItemTypesAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<WorkItemTypeDto> CreateWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        CreateWorkItemTypeRequest request,
        CancellationToken cancellationToken = default
    );

    Task<WorkItemTypeDto> UpdateWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        Guid workItemTypeId,
        UpdateWorkItemTypeRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteWorkItemTypeAsync(
        Guid userId,
        Guid boardId,
        Guid workItemTypeId,
        Guid? replacementTypeId = null,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ProjectBoardDto>> ListProjectBoardsAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<ProjectBoardDto> CreateProjectBoardAsync(
        Guid userId,
        Guid boardId,
        CreateProjectBoardRequest request,
        CancellationToken cancellationToken = default
    );

    Task<ProjectBoardDto> UpdateProjectBoardAsync(
        Guid userId,
        Guid boardId,
        Guid projectBoardId,
        UpdateProjectBoardRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteProjectBoardAsync(
        Guid userId,
        Guid boardId,
        Guid projectBoardId,
        CancellationToken cancellationToken = default
    );
}
