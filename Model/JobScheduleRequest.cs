using Api.JobManagement.Attributes;
using Api.JobManagement.Common.Constants.Hangfire;

namespace Api.JobManagement.Model
{
    /// <summary>
    /// Represents a request to schedule a job.
    /// </summary>
    public class JobScheduleRequest
    {
        /// <summary>
        /// Gets or sets the unique identifier for the job.
        /// </summary>
        public required string JobId { get; set; }

        /// <summary>
        /// Gets or sets the cron expression that defines the job's schedule.
        /// </summary>
        public required string CronExpression { get; set; }

        [AllowRangeAttribute(
            AllowableValues = [
                HangfireQueues.Default,
                HangfireQueues.Critical,
                HangfireQueues.Normal,
                HangfireQueues.Email,
            ]
        )]
        public string Queue { get; set; } = HangfireQueues.Default;
    }
}
