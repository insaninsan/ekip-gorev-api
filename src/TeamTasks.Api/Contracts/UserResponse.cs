using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Contracts;

public record UserResponse(int Id, string Name, UserRole Role);

/// <summary>Başka cevapların içinde bir kullanıcıya işaret eder.</summary>
public record UserSummary(int Id, string Name);
