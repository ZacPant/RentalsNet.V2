using System;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RentalsNet.Helpers
{
    public static class BackgroundJobs
    {
        public static void Enqueue(Func<CancellationToken, Task> job, string name)
        {
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    await job(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // optional log
                }
                catch (Exception ex)
                {
                    try { Logger.LogException(ex, name); } catch { /* never throw from logger */ }
                }
            });
        }

        public static void Enqueue(Action job, string name)
            => Enqueue(ct => { job(); return Task.CompletedTask; }, name);
    }
}