using Hangfire.Client;
using Hangfire.Server;

namespace Api.JobManagement.Attributes
{
    public class SingleExecutionJobFilter : IClientFilter, IServerFilter
    {
        private static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan JobUniqueKeyTimeout = TimeSpan.FromHours(1);

        private readonly ILogger<SingleExecutionJobFilter> _logger;
        private readonly TimeSpan _lockTimeout;
        private readonly TimeSpan _jobUniqueKeyTimeout;

        public SingleExecutionJobFilter(ILogger<SingleExecutionJobFilter> logger)
            : this(logger, DefaultLockTimeout, JobUniqueKeyTimeout)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public SingleExecutionJobFilter(ILogger<SingleExecutionJobFilter> logger,
            TimeSpan lockTimeout, TimeSpan jobUniqueKeyTimeout)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _lockTimeout = lockTimeout;
            _jobUniqueKeyTimeout = jobUniqueKeyTimeout;
        }

        public void OnCreated(CreatedContext context) { }

        public void OnCreating(CreatingContext filterContext)
        {
            if (!filterContext.Job.IsSingleExecutionJob()) { return; }
            _logger.LogInformation("Creating job '{JobName}'...", filterContext.Job.Method.Name);
            if (!filterContext.Job.MarkAsExecuting(filterContext.Connection, _logger, _lockTimeout, _jobUniqueKeyTimeout))
            {
                _logger.LogWarning("Job '{JobName}' is already running, skipping...", filterContext.Job.Method.Name);
                filterContext.Canceled = true;
            }
        }

        public void OnPerformed(PerformedContext filterContext)
        {
            if (!filterContext.BackgroundJob.Job.IsSingleExecutionJob()) { return; }
            _logger.LogInformation("Performing job '{JobName}'...", filterContext.BackgroundJob.Job.Method.Name);
            filterContext.BackgroundJob.Job.RemoveExecutingMark(filterContext.Connection, _logger, _lockTimeout);
        }

        public void OnPerforming(PerformingContext context) { }
    }
}
