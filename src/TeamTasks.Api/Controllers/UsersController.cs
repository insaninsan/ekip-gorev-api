using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Data;

namespace TeamTasks.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<UserResponse>> List(CancellationToken cancellationToken) =>
        db.Users
            .OrderBy(u => u.Id)
            .Select(u => new UserResponse(u.Id, u.Name, u.Role))
            .ToListAsync(cancellationToken);
}
