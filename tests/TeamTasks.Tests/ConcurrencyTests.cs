using System.Net;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Domain;
using static TeamTasks.Tests.TestApi;

namespace TeamTasks.Tests;

public class ConcurrencyTests : IDisposable
{
    private readonly TestApi _api = new();

    public void Dispose() => _api.Dispose();

    // Vaka metnindeki düşünme sorusu: aynı kişinin görevleri aynı anda başlatılıyor.
    [Fact]
    public async Task Simultaneous_starts_cannot_exceed_the_limit()
    {
        var taskIds = new List<int>();
        for (var i = 0; i < 12; i++)
        {
            taskIds.Add(await _api.CreateTaskAsync(Mehmet));
        }

        var responses = await Task.WhenAll(taskIds.Select((id, i) => Task.Run(() =>
            _api.ChangeStatusAsync(id, TaskItemStatus.InProgress, i % 2 == 0 ? Mehmet : Ayse))));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var list = await _api.SendAsync(HttpMethod.Get, $"/api/tasks?status=InProgress&assigneeId={Mehmet}", Ayse);
        Assert.Equal(3, (await ReadAsync<PagedResponse<TaskResponse>>(list)).TotalCount);
    }
}
