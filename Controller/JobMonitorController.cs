using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc;

namespace Api.JobManagement.Controller
{
    /// <summary>
    /// Controller for managing background jobs.
    /// </summary>
    [Route("api/job-monitor")]
    [ApiController]
    public class JobMonitorController : ControllerBase
    {
        private readonly IMonitoringApi _monitoringApi;

        public JobMonitorController()
        {
            _monitoringApi = JobStorage.Current.GetMonitoringApi();
        }

        /// <summary>
        /// Shows the dashboard for monitoring jobs.
        /// </summary>
        /// <returns></returns>
        [HttpGet("enqueued")]
        public IActionResult GetEnqueuedJobs()
        {
            var jobs = _monitoringApi.EnqueuedJobs("default", 0, 20);
            return Ok(jobs);
        }

        /// <summary>
        /// Gets the list of processing jobs.
        /// </summary>
        /// <returns></returns>
        [HttpGet("processing")]
        public IActionResult GetProcessingJobs()
        {
            var jobs = _monitoringApi.ProcessingJobs(0, 20);
            return Ok(jobs);
        }

        /// <summary>
        /// Gets the list of succeeded jobs.
        /// </summary>
        /// <returns></returns>
        [HttpGet("succeeded")]
        public IActionResult GetSucceededJobs()
        {
            var succeededJobs = _monitoringApi.SucceededJobs(0, 20);
            return Ok(succeededJobs);
        }

        /// <summary>
        /// Gets the list of failed jobs.
        /// </summary>
        /// <returns></returns>
        [HttpGet("failed")]
        public IActionResult GetFailedJobs()
        {
            var succeededJobs = _monitoringApi.FailedJobs(0, 20);
            return Ok(succeededJobs);
        }

        /// <summary>
        /// Gets the list of servers.
        /// </summary>
        /// <returns></returns>
        [HttpGet("servers")]
        public IActionResult GetServers()
        {
            var servers = _monitoringApi.Servers();
            return Ok(servers);
        }

        /// <summary>
        /// Gets the statistics of recurring jobs.
        /// </summary>
        /// <returns></returns>
        [HttpGet("statistics")]
        public IActionResult GetRecurringJobs()
        {
            var statistics = _monitoringApi.GetStatistics();
            return Ok(statistics);
        }
    }
}
