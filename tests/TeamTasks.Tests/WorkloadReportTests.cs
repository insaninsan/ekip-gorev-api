using Microsoft.Extensions.DependencyInjection;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Data;
using TeamTasks.Api.Domain;
using static TeamTasks.Tests.TestApi;

namespace TeamTasks.Tests;

public class WorkloadReportTests : IDisposable
{
    private readonly TestApi _api = new();
    private readonly DateTime _now = DateTime.UtcNow;

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Report_counts_open_overdue_and_recent_average_per_user()
    {
        var yesterday = DateOnly.FromDateTime(_now).AddDays(-1);
        var tomorrow = DateOnly.FromDateTime(_now).AddDays(1);
        await SaveAsync(
            NewTask(yesterday),                                                        // açık, gecikmiş
            NewTask(yesterday, startedAt: _now.AddDays(-2)),                           // açık, gecikmiş
            NewTask(tomorrow),                                                         // açık
            NewTask(yesterday, _now.AddDays(-5), _now.AddDays(-5).AddHours(10)),       // 10 saat
            NewTask(yesterday, _now.AddDays(-40), _now.AddDays(-40).AddHours(100)),    // pencere dışında
            NewTask(yesterday, _now.AddDays(-31), _now.AddDays(-31).AddHours(48)));    // 48 saat, pencere içinde bitti

        var report = await GetReportAsync();

        var mehmet = report.Single(r => r.UserId == Mehmet);
        Assert.Equal(3, mehmet.OpenTaskCount);
        Assert.Equal(2, mehmet.OverdueTaskCount);
        Assert.Equal(29, mehmet.AverageCompletionHours!.Value, precision: 2);
    }

    [Fact]
    public async Task Users_without_tasks_are_listed_and_due_today_is_not_overdue()
    {
        await SaveAsync(NewTask(DateOnly.FromDateTime(_now)));

        var report = await GetReportAsync();

        Assert.Equal([Ayse, Mehmet, Zeynep, Can], report.Select(r => r.UserId));
        Assert.Equal(0, report.Single(r => r.UserId == Mehmet).OverdueTaskCount);
        Assert.Equal(new WorkloadRow(Can, "Can", 0, 0, null), report.Single(r => r.UserId == Can));
    }

    private static TaskItem NewTask(DateOnly dueDate, DateTime? startedAt = null, DateTime? completedAt = null)
    {
        var mehmet = new User { Id = Mehmet, Name = "Mehmet" };
        var task = new TaskItem { Title = "Rapor", AssigneeId = Mehmet, DueDate = dueDate };
        if (startedAt is not null)
        {
            task.ChangeStatus(TaskItemStatus.InProgress, mehmet, startedAt.Value);
        }
        if (completedAt is not null)
        {
            task.ChangeStatus(TaskItemStatus.Done, mehmet, completedAt.Value);
        }
        return task;
    }

    private async Task SaveAsync(params TaskItem[] tasks)
    {
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Tasks.AddRange(tasks);
        await db.SaveChangesAsync();
    }

    private async Task<List<WorkloadRow>> GetReportAsync()
    {
        var response = await _api.SendAsync(HttpMethod.Get, "/api/reports/workload", Ayse);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<List<WorkloadRow>>(response);
    }
}
