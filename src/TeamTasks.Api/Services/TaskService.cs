using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
        await using var transaction = await BeginWriteAsync(ct);
        var task = await FindAsync(id, ct);
        var newAssigneeId = request.AssigneeId!.Value;
        await EnsureAssigneeExistsAsync(newAssigneeId, ct);
        if (task.Status == TaskItemStatus.InProgress && task.AssigneeId != newAssigneeId)
        {
            await EnsureCanTakeActiveTaskAsync(newAssigneeId, ct);
        }

        task.Title = request.Title!;
        task.Description = request.Description;
        task.AssigneeId = newAssigneeId;
        task.Priority = request.Priority!.Value;
        task.DueDate = request.DueDate!.Value;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<TaskResponse> ChangeStatusAsync(
        int id, TaskItemStatus newStatus, User changedBy, CancellationToken ct)
    {
        await using var transaction = await BeginWriteAsync(ct);
        var task = await db.Tasks.Include(t => t.SubTasks).SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw TaskNotFound(id);

        task.ChangeStatus(newStatus, changedBy, clock.GetUtcNow().UtcDateTime);
        if (newStatus == TaskItemStatus.InProgress)
        {
            await EnsureCanTakeActiveTaskAsync(task.AssigneeId, ct);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task<List<StatusChangeResponse>> GetStatusHistoryAsync(int id, CancellationToken ct)
    {
        if (!await db.Tasks.AnyAsync(t => t.Id == id, ct))
        {
            throw TaskNotFound(id);
        }

        return await db.StatusChanges
            .Where(c => c.TaskItemId == id)
            .OrderBy(c => c.Id)
            .Select(c => new StatusChangeResponse(
                c.FromStatus,
                c.ToStatus,
                new UserSummary(c.ChangedByUserId, c.ChangedBy!.Name),
                c.ChangedAt))
            .ToListAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        // Alt görevler ve durum geçmişi veritabanındaki cascade ile birlikte silinir.
        var deletedCount = await db.Tasks.Where(t => t.Id == id).ExecuteDeleteAsync(ct);
        if (deletedCount == 0)
        {
            throw TaskNotFound(id);
        }
    }

    public async Task<SubTaskResponse> AddSubTaskAsync(int taskId, AddSubTaskRequest request, CancellationToken ct)
    {
        await using var transaction = await BeginWriteAsync(ct);
        var task = await FindAsync(taskId, ct);
        var subTask = task.AddSubTask(request.Title!);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new SubTaskResponse(subTask.Id, subTask.Title, subTask.IsCompleted);
    }

    public async Task<SubTaskResponse> CompleteSubTaskAsync(int taskId, int subTaskId, CancellationToken ct)
    {
        await using var transaction = await BeginWriteAsync(ct);
        var subTask = await db.SubTasks
            .SingleOrDefaultAsync(s => s.Id == subTaskId && s.TaskItemId == taskId, ct)
            ?? throw new AppException(ErrorKind.NotFound, "subtask_not_found",
                $"{taskId} numaralı görevde {subTaskId} numaralı alt görev yok.");

        subTask.Complete();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new SubTaskResponse(subTask.Id, subTask.Title, subTask.IsCompleted);
    }

    /// <summary>
    /// "Oku, kuralı kontrol et, yaz" adımlarını tek parça yapar. SQLite'ta bu transaction yazma kilidini
    /// en başta alır (BEGIN IMMEDIATE): ikinci istek bekler ve ilkinin sonucunu görerek kontrol yapar.
    /// </summary>
    private Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) =>
        db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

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

    /// <summary>
    /// Kullanıcının bir aktif görev daha alabileceğini doğrular. Veritabanındaki kayıtlı durumu sayar;
    /// bu yüzden yeni durum veya yeni atanan kişi kaydedilmeden önce çağrılmalıdır.
    /// </summary>
    private async Task EnsureCanTakeActiveTaskAsync(int userId, CancellationToken ct)
    {
        var activeCount = await db.Tasks.CountAsync(
            t => t.AssigneeId == userId && t.Status == TaskItemStatus.InProgress, ct);

        if (activeCount >= TaskLimits.MaxInProgressPerUser)
        {
            throw new AppException(ErrorKind.Conflict, "in_progress_limit",
                $"Bir kullanıcının aynı anda en fazla {TaskLimits.MaxInProgressPerUser} görevi InProgress olabilir.");
        }
    }

    private static AppException TaskNotFound(int id) =>
        new(ErrorKind.NotFound, "task_not_found", $"{id} numaralı görev bulunamadı.");
}
