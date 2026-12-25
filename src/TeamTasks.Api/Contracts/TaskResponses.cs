using System.Linq.Expressions;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Contracts;

public record SubTaskResponse(int Id, string Title, bool IsCompleted);

public record TaskResponse(
    int Id,
    string Title,
    string? Description,
    UserSummary Assignee,
    TaskPriority Priority,
    DateOnly DueDate,
    TaskItemStatus Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    IEnumerable<SubTaskResponse> SubTasks)
{
    /// <summary>EF Core bunu SQL'e çevirir; yalnızca cevapta gereken sütunlar okunur.</summary>
    public static readonly Expression<Func<TaskItem, TaskResponse>> FromTask = task => new TaskResponse(
        task.Id,
        task.Title,
        task.Description,
        new UserSummary(task.AssigneeId, task.Assignee!.Name),
        task.Priority,
        task.DueDate,
        task.Status,
        task.CreatedAt,
        task.StartedAt,
        task.CompletedAt,
        task.SubTasks
            .OrderBy(s => s.Id)
            .Select(s => new SubTaskResponse(s.Id, s.Title, s.IsCompleted))
            .ToList());
}

public record StatusChangeResponse(
    TaskItemStatus FromStatus,
    TaskItemStatus ToStatus,
    UserSummary ChangedBy,
    DateTime ChangedAt);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
