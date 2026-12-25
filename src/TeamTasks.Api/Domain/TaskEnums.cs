namespace TeamTasks.Api.Domain;

// Sayısal değerler sıralıdır: bir sonraki durum her zaman bir fazlasıdır.
public enum TaskItemStatus
{
    ToDo = 0,
    InProgress = 1,
    Done = 2
}

public enum TaskPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}
