namespace TeamTasks.Api.Domain;

public enum UserRole
{
    Member = 0,
    Manager = 1
}

public class User
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public UserRole Role { get; init; }
}
