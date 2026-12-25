using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<SubTask> SubTasks => Set<SubTask>();
    public DbSet<StatusChange> StatusChanges => Set<StatusChange>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Name).HasMaxLength(100);
            user.HasData(
                new User { Id = 1, Name = "Ayşe", Role = UserRole.Manager },
                new User { Id = 2, Name = "Mehmet", Role = UserRole.Member },
                new User { Id = 3, Name = "Zeynep", Role = UserRole.Member },
                new User { Id = 4, Name = "Can", Role = UserRole.Member });
        });

        modelBuilder.Entity<TaskItem>(task =>
        {
            task.Property(t => t.Title).HasMaxLength(TaskLimits.TitleLength);
            task.Property(t => t.Description).HasMaxLength(TaskLimits.DescriptionLength);
            task.HasOne(t => t.Assignee).WithMany()
                .HasForeignKey(t => t.AssigneeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Açık/geciken sayıları ve "3 aktif görev" kontrolü.
            task.HasIndex(t => new { t.AssigneeId, t.Status, t.DueDate });
            // Son 30 günde tamamlananların ortalaması; StartedAt sayesinde tabloya gitmeden okunur.
            task.HasIndex(t => new { t.AssigneeId, t.CompletedAt, t.StartedAt });
        });

        modelBuilder.Entity<SubTask>()
            .Property(s => s.Title).HasMaxLength(TaskLimits.TitleLength);

        modelBuilder.Entity<StatusChange>()
            .HasOne(c => c.ChangedBy).WithMany()
            .HasForeignKey(c => c.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
