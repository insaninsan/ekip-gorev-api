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

    // Durum dışarıdan atanamaz.
    public TaskItemStatus Status { get; private set; } = TaskItemStatus.ToDo;
    public DateTime CreatedAt { get; init; }
    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public List<SubTask> SubTasks { get; } = [];
    public List<StatusChange> StatusChanges { get; } = [];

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
