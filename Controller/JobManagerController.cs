using System.Text.Json;
using Api.JobManagement.ApplicationServices.JobModule.Abstracts;
using Api.JobManagement.Attributes;
using Api.JobManagement.Common.Constants.Hangfire;
using Api.JobManagement.Model;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.JobManagement.Controller
{
    /// <summary>
    /// Controller for managing background jobs.
    /// </summary>
    [Route("api/job-manager")]
    [ApiController]
    public class JobManagerController : ControllerBase
    {
        private readonly JobLoader _jobLoader; // Service to load job definitions.
        private readonly IBackgroundJobClient _backgroundJobClient; // Client to manage background jobs.
        private readonly IEnumerable<IBackgroundJob> _backgroundJobs; // Collection of registered background jobs.

        //private readonly ILogger<JobManagerController> _logger; // Logger for the controller.

        /// <summary>
        /// Initializes a new instance of the <see cref="JobManagerController"/> class.
        /// </summary>
        /// <param name="jobLoader">The job loader service.</param>
        /// <param name="backgroundJobClient">The background job client.</param>
        /// <param name="backgroundJobs">The collection of registered background jobs.</param>
        public JobManagerController(
            JobLoader jobLoader,
            IBackgroundJobClient backgroundJobClient,
            IEnumerable<IBackgroundJob> backgroundJobs
        )
        {
            _jobLoader = jobLoader;
            _backgroundJobClient = backgroundJobClient;
            _backgroundJobs = backgroundJobs;
        }

        /// <summary>
        /// Updates the schedule of a recurring job.
        /// </summary>
        /// <param name="request">The request containing job ID and cron expression.</param>
        /// <returns>An IActionResult indicating the result of the operation.</returns>
        [HttpPost("update-schedule")]
        public IActionResult UpdateJobSchedule([FromBody] JobScheduleRequest request)
        {
            var job = _backgroundJobs.FirstOrDefault(j =>
                j.Id.Equals(request.JobId, StringComparison.OrdinalIgnoreCase)
            );
            if (job is null)
            {
                return NotFound($"Job '{request.JobId}' not found.");
            }
            RecurringJob.AddOrUpdate(
                request.JobId,
                () => job.Execute(default),
                request.CronExpression
            );

            return Ok($"Job '{request.JobId}' rescheduled to '{request.CronExpression}'");
        }

        /// <summary>
        /// Reloads the job schedule from the job loader (reload sysconfig).
        /// </summary>
        /// <returns>An IActionResult indicating the result of the operation.</returns>
        [HttpPost("reload-schedule")]
        public IActionResult ReloadSchedule()
        {
            _jobLoader.LoadJobs();
            return Ok($"Job reloaded");
        }

        /// <summary>
        /// Triggers a specific job by Id.
        /// </summary>
        /// <param name="jobId">The Id of the job to trigger.</param>
        /// <param name="jsonParameters"></param>
        /// <param name="queue"></param>
        /// <returns>An IActionResult indicating the result of the operation.</returns>
        [HttpPost("trigger/{jobId}")]
        public IActionResult TriggerJob(
            string jobId,
            string? jsonParameters,
            [AllowRangeAttribute(
                AllowableValues = [
                    HangfireQueues.Default,
                    HangfireQueues.Critical,
                    HangfireQueues.Normal,
                    HangfireQueues.Email,
                ]
            )]
                string queue = HangfireQueues.Default
        )
        {
            var job = _backgroundJobs.FirstOrDefault(j =>
                j.Id.Equals(jobId, StringComparison.OrdinalIgnoreCase)
            );
            var connection = JobStorage.Current.GetConnection();
            if (job == null)
            {
                return NotFound($"Job '{jobId}' not found.");
            }
            var jobCreatetedId = _backgroundJobClient.Enqueue(
                queue,
                () => job.Execute(jsonParameters)
            );

            return Ok($"Job '{jobId}' triggered with id {jobCreatetedId}.");
        }

        /// <summary>
        /// Triggers a specific job by Id.
        /// </summary>
        /// <param name="jobId">The Id of the job to trigger.</param>
        /// <param name="jsonParameters"></param>
        /// <param name="queue"></param>
        /// <param name="retryTime"></param>
        /// <returns>An IActionResult indicating the result of the operation.</returns>
        [HttpPost("trigger-retry/{jobId}")]
        public IActionResult TriggerRetryJob(
            string jobId,
            string? jsonParameters,
            [AllowRangeAttribute(
                AllowableValues = [
                    HangfireQueues.Default,
                    HangfireQueues.Critical,
                    HangfireQueues.Normal,
                    HangfireQueues.Email,
                ]
            )]
                string queue = HangfireQueues.Default,
            params int[] retryTime
        )
        {
            var job = _backgroundJobs.FirstOrDefault(j =>
                j.Id.Equals(jobId, StringComparison.OrdinalIgnoreCase)
            );
            var connection = JobStorage.Current.GetConnection();
            if (job is null)
            {
                return NotFound($"Job '{jobId}' not found.");
            }

            // Tạo 1 job mới với các tham số đã truyền vào theo Type
            Job jobCreated = new(
                job.GetType(),
                job.GetType().GetMethod(nameof(job.Execute)),
                jsonParameters,
                new[] { DateTime.Now }
            );
            string jobCreatetedId = string.Empty;
            // Sử dụng lock để tránh job chạy mà chưa kịp thêm tham số retry
            using (
                var @lock = connection.AcquireDistributedLock(
                    jobCreated.GetJobUniqueIdWithParamHashCode(),
                    TimeSpan.FromSeconds(30)
                )
            )
            {
                jobCreatetedId = _backgroundJobClient.Create(jobCreated, new EnqueuedState(queue));
                // Kiểm tra có tham số retryTime không, nếu không thì hủy khóa
                if (retryTime is null || retryTime.Length == 0)
                {
                    @lock.Dispose();
                }
                else
                {
                    // Nếu có thì thêm tham số retryTime vào job
                    connection.SetJobParameter(
                        jobCreatetedId,
                        "RetryTimes",
                        JsonSerializer.Serialize(retryTime)
                    );
                }
                //_backgroundJobClient.ChangeState(jobCreatetedId, new EnqueuedState()); // Đẩy job vào queue để chạy ngay
            }

            return Ok($"Job '{jobId}' triggered with id {jobCreatetedId}.");
        }

        /// <summary>
        /// Triggers a schedule job by Id.
        /// </summary>
        /// <param name="jobId">The Id of the job to trigger.</param>
        /// <param name="jsonParameters"></param>
        /// <param name="time"></param>
        /// <param name="queue"></param>
        /// <returns>An IActionResult indicating the result of the operation.</returns>
        [HttpPost("trigger-schedule/{jobId}")]
        public IActionResult TriggerScheduleJob(
            string jobId,
            string? jsonParameters,
            DateTime time,
            [AllowRangeAttribute(
                AllowableValues = [
                    HangfireQueues.Default,
                    HangfireQueues.Critical,
                    HangfireQueues.Normal,
                    HangfireQueues.Email,
                ]
            )]
                string queue = HangfireQueues.Default
        )
        {
            var job = _backgroundJobs.FirstOrDefault(j =>
                j.Id.Equals(jobId, StringComparison.OrdinalIgnoreCase)
            );
            if (job is null)
            {
                return NotFound($"Job '{jobId}' not found.");
            }
            var jobCreatetedId = BackgroundJob.Schedule(
                queue,
                () => job.Execute(jsonParameters),
                time
            );
            return Ok($"Job '{jobId}' triggered schedule with id {jobCreatetedId}.");
        }

        ///// <summary>
        ///// Hủy job
        ///// </summary>
        ///// <param name="jobCreatetedId">The Id of the job to trigger.</param>
        ///// <returns>An IActionResult indicating the result of the operation.</returns>
        //[HttpPost("cancel/{jobCreatetedId}")]
        //public IActionResult CancelJob(string jobCreatetedId)
        //{
        //    // Hủy trước khi chạy:
        //    BackgroundJob.Delete(jobCreatetedId);
        //    return Ok($"Job '{jobId}' triggered with id {jobCreatetedId}.");
        //}
    }
}
