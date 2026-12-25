using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Data;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Services;

public class WorkloadReportService(AppDbContext db, TimeProvider clock)
{
    private const int CompletionWindowDays = 30;

    public Task<List<WorkloadRow>> GetAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var completedSince = now.AddDays(-CompletionWindowDays);

        // Users'tan başladığı için hiç görevi olmayan kullanıcı da listede kalır.
        // Süre farkı (julianday) LINQ ile ifade edilemediğinden SQL elle yazıldı;
        // {…} değerleri metne eklenmez, EF Core tarafından parametre olarak gönderilir.
        return db.Database.SqlQuery<WorkloadRow>($"""
            SELECT
                u.Id   AS UserId,
                u.Name AS UserName,
                (SELECT COUNT(*)
                   FROM Tasks t
                  WHERE t.AssigneeId = u.Id
                    AND t.Status IN ({(int)TaskItemStatus.ToDo}, {(int)TaskItemStatus.InProgress})
                ) AS OpenTaskCount,
                (SELECT COUNT(*)
                   FROM Tasks t
                  WHERE t.AssigneeId = u.Id
                    AND t.Status IN ({(int)TaskItemStatus.ToDo}, {(int)TaskItemStatus.InProgress})
                    AND t.DueDate < {today}
                ) AS OverdueTaskCount,
                (SELECT ROUND(AVG(julianday(t.CompletedAt) - julianday(t.StartedAt)) * 24, 2)
                   FROM Tasks t
                  WHERE t.AssigneeId = u.Id
                    AND t.CompletedAt >= {completedSince}
                ) AS AverageCompletionHours
            FROM Users u
            ORDER BY u.Id
            """).ToListAsync(ct);
    }
}
