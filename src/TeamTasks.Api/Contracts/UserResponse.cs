using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Contracts;

public record UserResponse(int Id, string Name, UserRole Role);
