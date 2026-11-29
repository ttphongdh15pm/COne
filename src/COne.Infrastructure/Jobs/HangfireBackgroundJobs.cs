using System.Linq.Expressions;
using COne.Application.Jobs;
using Hangfire;

namespace COne.Infrastructure.Jobs;

internal sealed class HangfireBackgroundJobs(IBackgroundJobClient client) : IBackgroundJobs
{
    public string Enqueue<TJob>(Expression<Func<TJob, Task>> job) => client.Enqueue(job);

    public string Schedule<TJob>(Expression<Func<TJob, Task>> job, DateTimeOffset at) => client.Schedule(job, at);

    public bool Cancel(string jobId) => client.Delete(jobId);
}
