using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Data;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Services;

public class TaskService(AppDbContext db, TimeProvider clock)
{
    public async Task<PagedResponse<TaskResponse>> ListAsync(TaskListQuery query, CancellationToken ct)
    {
        IQueryable<TaskItem> tasks = db.Tasks;
        if (query.Status is { } status)
        {
            tasks = tasks.Where(t => t.Status == status);
        }
        if (query.AssigneeId is { } assigneeId)
        {
            tasks = tasks.Where(t => t.AssigneeId == assigneeId);
        }

        var totalCount = await tasks.CountAsync(ct);
        var items = await tasks
            .OrderBy(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(TaskResponse.FromTask)
            .ToListAsync(ct);

        return new PagedResponse<TaskResponse>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<TaskResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Tasks.Where(t => t.Id == id).Select(TaskResponse.FromTask).SingleOrDefaultAsync(ct)
        ?? throw TaskNotFound(id);

    public async Task<TaskResponse> CreateAsync(SaveTaskRequest request, CancellationToken ct)
    {
        await EnsureAssigneeExistsAsync(request.AssigneeId!.Value, ct);

        var task = new TaskItem
        {
            Title = request.Title!,
            Description = request.Description,
            AssigneeId = request.AssigneeId.Value,
            Priority = request.Priority!.Value,
            DueDate = request.DueDate!.Value,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);

        return await GetAsync(task.Id, ct);
    }

    public async Task<TaskResponse> UpdateAsync(int id, SaveTaskRequest request, CancellationToken ct)
    {
        var task = await FindAsync(id, ct);
        await EnsureAssigneeExistsAsync(request.AssigneeId!.Value, ct);

        task.Title = request.Title!;
        task.Description = request.Description;
        task.AssigneeId = request.AssigneeId.Value;
        task.Priority = request.Priority!.Value;
        task.DueDate = request.DueDate!.Value;
        await db.SaveChangesAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        db.Tasks.Remove(await FindAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task<SubTaskResponse> AddSubTaskAsync(int taskId, AddSubTaskRequest request, CancellationToken ct)
    {
        var task = await FindAsync(taskId, ct);
        var subTask = task.AddSubTask(request.Title!);
        await db.SaveChangesAsync(ct);

        return new SubTaskResponse(subTask.Id, subTask.Title, subTask.IsCompleted);
    }

    public async Task<SubTaskResponse> CompleteSubTaskAsync(int taskId, int subTaskId, CancellationToken ct)
    {
        var subTask = await db.SubTasks
            .SingleOrDefaultAsync(s => s.Id == subTaskId && s.TaskItemId == taskId, ct)
            ?? throw new AppException(ErrorKind.NotFound, "subtask_not_found",
                $"{taskId} numaralı görevde {subTaskId} numaralı alt görev yok.");

        subTask.Complete();
        await db.SaveChangesAsync(ct);

        return new SubTaskResponse(subTask.Id, subTask.Title, subTask.IsCompleted);
    }

    private async Task<TaskItem> FindAsync(int id, CancellationToken ct) =>
        await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw TaskNotFound(id);

    private async Task EnsureAssigneeExistsAsync(int userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct))
        {
            throw new AppException(ErrorKind.Invalid, "assignee_not_found",
                $"Atanmak istenen kullanıcı bulunamadı: {userId}.");
        }
    }

    private static AppException TaskNotFound(int id) =>
        new(ErrorKind.NotFound, "task_not_found", $"{id} numaralı görev bulunamadı.");
}
