namespace TeamTasks.Api.Domain;

/// <summary>Bir görevin durum geçmişindeki tek satır: kim, ne zaman, nereden nereye.</summary>
public class StatusChange
{
    public int Id { get; init; }
    public int TaskItemId { get; init; }
    public TaskItemStatus FromStatus { get; init; }
    public TaskItemStatus ToStatus { get; init; }
    public int ChangedByUserId { get; init; }
    public User? ChangedBy { get; init; }
    public DateTime ChangedAt { get; init; }
}
