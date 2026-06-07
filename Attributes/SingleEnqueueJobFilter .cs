using Hangfire.Client;
using Hangfire.Server;

namespace Api.JobManagement.Attributes
{
    public class SingleEnqueueJobFilter : IClientFilter, IServerFilter
    {
        private static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan JobUniqueKeyTimeout = TimeSpan.FromHours(1);
        private readonly ILogger<SingleEnqueueJobFilter> _logger;
        private readonly TimeSpan _lockTimeout;
        private readonly TimeSpan _jobUniqueKeyTimeout;

        public SingleEnqueueJobFilter(ILogger<SingleEnqueueJobFilter> logger)
            : this(logger, DefaultLockTimeout, JobUniqueKeyTimeout) { }

        public SingleEnqueueJobFilter(ILogger<SingleEnqueueJobFilter> logger, TimeSpan lockTimeout, TimeSpan jobUniqueKeyTimeout)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _lockTimeout = lockTimeout;
            _jobUniqueKeyTimeout = jobUniqueKeyTimeout;
        }

        public void OnCreated(CreatedContext context) { }

        public void OnCreating(CreatingContext filterContext)
        {
            if (!filterContext.Job.IsSingleEnqueueJob()) return;
            _logger.LogInformation("Creating job '{JobName}'...", filterContext.Job.Method.Name);
            if (filterContext.Job.IsAlreadyEnqueued(filterContext.Connection))
            {
                _logger.LogWarning("Job '{JobName}' has already been enqueued, skipping...", filterContext.Job.Method.Name);
                filterContext.Canceled = true;
                return;
            }
            filterContext.Job.MarkAsEnqueued(filterContext.Connection);
            _logger.LogInformation("Job '{JobName}' has been enqueued successfully.", filterContext.Job.Method.Name);
        }

        public void OnPerformed(PerformedContext filterContext) { }

        public void OnPerforming(PerformingContext context)
        {
            if (!context.BackgroundJob.Job.IsSingleEnqueueJob()) return;
            context.BackgroundJob.Job.RemoveEnqueueMark(context.Connection);
            _logger.LogInformation("Job '{JobName}' completed, removing enqueue mark...", context.BackgroundJob.Job.Method.Name);
        }
    }
}
