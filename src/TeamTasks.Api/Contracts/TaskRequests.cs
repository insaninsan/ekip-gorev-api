using System.ComponentModel.DataAnnotations;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Contracts;

/// <summary>
/// Görev oluşturma ve güncelleme aynı alanları alır. Durum burada yoktur; yalnızca durum adresinden değişir.
/// Alanlar nullable'dır, çünkü eksik gönderilen değer varsayılana düşmek yerine hata vermelidir.
/// </summary>
public record SaveTaskRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [StringLength(TaskLimits.TitleLength, ErrorMessage = "Başlık en fazla {1} karakter olabilir.")]
    public string? Title { get; init; }

    [StringLength(TaskLimits.DescriptionLength, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    public string? Description { get; init; }

    [Required(ErrorMessage = "Atanan kişi zorunludur.")]
    public int? AssigneeId { get; init; }

    [Required(ErrorMessage = "Öncelik zorunludur: Low, Medium veya High.")]
    public TaskPriority? Priority { get; init; }

    [Required(ErrorMessage = "Son tarih zorunludur (yyyy-MM-dd).")]
    public DateOnly? DueDate { get; init; }
}

public record ChangeStatusRequest
{
    [Required(ErrorMessage = "Yeni durum zorunludur: InProgress veya Done.")]
    public TaskItemStatus? Status { get; init; }
}

public record AddSubTaskRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [StringLength(TaskLimits.TitleLength, ErrorMessage = "Başlık en fazla {1} karakter olabilir.")]
    public string? Title { get; init; }
}

public record TaskListQuery
{
    public TaskItemStatus? Status { get; init; }

    public int? AssigneeId { get; init; }

    [Range(1, 1_000_000, ErrorMessage = "Sayfa {1} ile {2} arasında olmalıdır.")]
    public int Page { get; init; } = 1;

    [Range(1, 100, ErrorMessage = "Sayfa boyutu {1} ile {2} arasında olmalıdır.")]
    public int PageSize { get; init; } = 20;
}
