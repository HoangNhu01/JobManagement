using Api.JobManagement.ApplicationServices.JobModule.Abstracts;
using Hangfire;
using Hangfire.Storage;
using System.Diagnostics;

namespace Api.JobManagement
{
    public class JobLoader
    {
        private readonly string defaultExecuteConfig = "*/1 * * * *";
        private readonly IConfiguration _configuration;
        private readonly IEnumerable<IBackgroundJob> _jobs;
        private readonly IStorageConnection _storageConnection;

        public JobLoader(
            IConfiguration configuration,
            IEnumerable<IBackgroundJob> jobs
        )
        {
            _configuration = configuration;
            _jobs = jobs;
            _storageConnection = JobStorage.Current.GetConnection();
        }

        /// <summary>
        /// Load job từ reflection
        /// </summary>
        public void LoadJobs()
        {
            // Update the problematic line in the LoadJobs method
            _ = _storageConnection
                .GetRecurringJobs()
                .Select(job => job.Id) // Extract the Ids from the recurring jobs
                .Except(_jobs.Select(job => job.Id))
                .All(x =>
                {
                    RecurringJob.RemoveIfExists(x);
                    return true;
                });

            foreach (var job in _jobs)
            {
                try
                {
                    if (job is IScheduledJob scheduledJob)
                    {
                        RecurringJob.AddOrUpdate(
                            scheduledJob.Id,
                            () => scheduledJob.Execute(default),
                            scheduledJob.TimeConfig ?? defaultExecuteConfig
                        );
                    }
                    else if (job is IBackgroundJob backgroundJob)
                    {
                        RecurringJob.AddOrUpdate(
                            backgroundJob.Id,
                            () => backgroundJob.Execute(default),
                            Cron.Never
                        );
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Cannot add {job.Id} to Queue. Error: {ex.Message}");
                }
            }
            //var parameters = new SampleInput
            //{
            //    NumberParam = 42,
            //    StringParam = "Hello",
            //    ListParam = new List<string> { "Item1", "Item2" }
            //};
            //string jsonParameters = JsonSerializer.Serialize(parameters);
            //BackgroundJob.Enqueue<SampleParametersJob>(x => x.Execute(jsonParameters));
        }
    }
}
