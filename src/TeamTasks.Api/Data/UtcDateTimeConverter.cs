using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TeamTasks.Api.Data;

/// <summary>
/// SQLite tarihin saat dilimini saklamaz. Bütün zamanları UTC yazdığımız için okurken de
/// UTC olarak işaretleriz; böylece JSON cevabında sonuna "Z" eklenir.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
