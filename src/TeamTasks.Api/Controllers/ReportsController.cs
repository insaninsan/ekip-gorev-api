using Microsoft.AspNetCore.Mvc;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Services;

namespace TeamTasks.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(WorkloadReportService workload) : ControllerBase
{
    [HttpGet("workload")]
    public Task<List<WorkloadRow>> Workload(CancellationToken ct) => workload.GetAsync(ct);
}
