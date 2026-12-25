using Microsoft.AspNetCore.Mvc;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Http;
using TeamTasks.Api.Services;

namespace TeamTasks.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(TaskService tasks, CurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<TaskResponse>> List([FromQuery] TaskListQuery query, CancellationToken ct) =>
        tasks.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<TaskResponse> Get(int id, CancellationToken ct) => tasks.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveTaskRequest request, CancellationToken ct)
    {
        var task = await tasks.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpPut("{id:int}")]
    public Task<TaskResponse> Update(int id, SaveTaskRequest request, CancellationToken ct) =>
        tasks.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await tasks.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/status")]
    public Task<TaskResponse> ChangeStatus(int id, ChangeStatusRequest request, CancellationToken ct) =>
        tasks.ChangeStatusAsync(id, request.Status!.Value, currentUser.User, ct);

    [HttpGet("{id:int}/status-history")]
    public Task<List<StatusChangeResponse>> StatusHistory(int id, CancellationToken ct) =>
        tasks.GetStatusHistoryAsync(id, ct);

    [HttpPost("{id:int}/subtasks")]
    [ProducesResponseType<SubTaskResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddSubTask(int id, AddSubTaskRequest request, CancellationToken ct)
    {
        var subTask = await tasks.AddSubTaskAsync(id, request, ct);
        return CreatedAtAction(nameof(Get), new { id }, subTask);
    }

    [HttpPost("{id:int}/subtasks/{subTaskId:int}/complete")]
    public Task<SubTaskResponse> CompleteSubTask(int id, int subTaskId, CancellationToken ct) =>
        tasks.CompleteSubTaskAsync(id, subTaskId, ct);
}
