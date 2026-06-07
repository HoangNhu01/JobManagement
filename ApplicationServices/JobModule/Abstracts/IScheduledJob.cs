namespace Api.JobManagement.ApplicationServices.JobModule.Abstracts
{
    /// <summary>
    /// Represents a background job that can be executed on a scheduled basis.
    /// </summary>
    public interface IScheduledJob : IBackgroundJob
    {
        /// <summary>
        /// Gets the Cron expression that defines the schedule for the job.
        /// </summary>
        string TimeConfig { get; }
    }
}
