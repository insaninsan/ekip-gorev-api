namespace TeamTasks.Api.Domain;

// Adı "Task" değil, çünkü System.Threading.Tasks.Task ile karışırdı.
public class TaskItem
{
    public int Id { get; init; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskPriority Priority { get; set; }
    public DateOnly DueDate { get; set; }
    public int AssigneeId { get; set; }
    public User? Assignee { get; init; }

    // Dışarıdan atanamaz; tek yol ChangeStatus'tur.
    public TaskItemStatus Status { get; private set; } = TaskItemStatus.ToDo;
    public DateTime CreatedAt { get; init; }
    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public List<SubTask> SubTasks { get; } = [];
    public List<StatusChange> StatusChanges { get; } = [];

    /// <summary>
    /// Görevi bir sonraki duruma geçirir ve geçmişe yazar.
    /// Çağırmadan önce <see cref="SubTasks"/> yüklenmiş olmalıdır.
    /// Kişi başı aktif görev sınırı diğer görevleri de ilgilendirdiği için TaskService'tedir.
    /// </summary>
    public void ChangeStatus(TaskItemStatus newStatus, User changedBy, DateTime now)
    {
        if (changedBy.Id != AssigneeId && changedBy.Role != UserRole.Manager)
        {
            throw new AppException(ErrorKind.Forbidden, "not_assignee_or_manager",
                "Görevin durumunu yalnızca atanan kişi veya bir yönetici değiştirebilir.");
        }

        if (newStatus != Status + 1)
        {
            throw new AppException(ErrorKind.Conflict, "invalid_status_transition",
                $"Görev {Status} durumundan {newStatus} durumuna geçirilemez. " +
                "Durum yalnızca ToDo → InProgress → Done sırasıyla ilerler.");
        }

        var openSubTasks = SubTasks.Count(s => !s.IsCompleted);
        if (newStatus == TaskItemStatus.Done && openSubTasks > 0)
        {
            throw new AppException(ErrorKind.Conflict, "open_subtasks",
                $"Görev tamamlanamaz: {openSubTasks} alt görev henüz tamamlanmadı.");
        }

        StatusChanges.Add(new StatusChange
        {
            FromStatus = Status,
            ToStatus = newStatus,
            ChangedByUserId = changedBy.Id,
            ChangedAt = now
        });

        Status = newStatus;
        if (newStatus == TaskItemStatus.InProgress)
        {
            StartedAt = now;
        }
        else
        {
            CompletedAt = now;
        }
    }

    public SubTask AddSubTask(string title)
    {
        // Aksi halde "Done görevin bütün alt görevleri tamamlanmıştır" kuralı sonradan bozulurdu.
        if (Status == TaskItemStatus.Done)
        {
            throw new AppException(ErrorKind.Conflict, "task_already_done",
                "Tamamlanmış göreve alt görev eklenemez.");
        }

        var subTask = new SubTask { Title = title };
        SubTasks.Add(subTask);
        return subTask;
    }
}
