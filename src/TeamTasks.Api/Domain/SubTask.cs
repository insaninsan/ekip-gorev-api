namespace TeamTasks.Api.Domain;

public class SubTask
{
    public int Id { get; init; }
    public int TaskItemId { get; init; }
    public required string Title { get; init; }
    public bool IsCompleted { get; private set; }

    public void Complete() => IsCompleted = true;
}
