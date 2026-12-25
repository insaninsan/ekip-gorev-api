using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Data;

/// <summary>
/// Raporu denemek için 10.000 görev ekler. 3 aktif görev sınırını bilerek uygulamaz (vaka buna izin veriyor);
/// diğer kurallar korunur, çünkü durumlar yine TaskItem.ChangeStatus ile ilerletilir.
/// </summary>
public class SampleDataSeeder(AppDbContext db, TimeProvider clock)
{
    private const int TaskCount = 10_000;

    public async Task<int> SeedAsync()
    {
        var random = new Random(42); // Sabit tohum: her çalıştırmada aynı dağılım.
        var now = clock.GetUtcNow().UtcDateTime;
        var users = await db.Users.AsNoTracking().ToListAsync();

        db.Tasks.AddRange(Enumerable.Range(1, TaskCount)
            .Select(number => CreateTask(number, users[random.Next(users.Count)], random, now)));
        await db.SaveChangesAsync();

        return TaskCount;
    }

    private static TaskItem CreateTask(int number, User assignee, Random random, DateTime now)
    {
        var createdAt = now.AddDays(-random.Next(15, 120)).AddMinutes(-random.Next(1440));
        var task = new TaskItem
        {
            Title = $"Örnek görev {number}",
            AssigneeId = assignee.Id,
            Priority = (TaskPriority)random.Next(3),
            DueDate = DateOnly.FromDateTime(createdAt).AddDays(random.Next(5, 150)),
            CreatedAt = createdAt
        };

        // Yaklaşık %20 ToDo, %10 InProgress, %70 Done.
        var roll = random.Next(100);
        if (roll >= 20)
        {
            var startedAt = createdAt.AddHours(random.Next(1, 120));
            task.ChangeStatus(TaskItemStatus.InProgress, assignee, startedAt);
            if (roll >= 30)
            {
                task.ChangeStatus(TaskItemStatus.Done, assignee, startedAt.AddHours(random.Next(1, 240)));
            }
        }

        return task;
    }
}
