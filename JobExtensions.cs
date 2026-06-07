using System.Globalization;
using Api.JobManagement.Attributes;
using Hangfire.Common;
using Hangfire.Storage;

namespace Api.JobManagement
{
    public static class JobExtensions
    {
        // Check if the job is marked as Single Execution
        public static bool IsSingleExecutionJob(this Job job)
        {
            return job.Method.GetCustomAttributes(typeof(SingleExecutionJobAttribute), false).Length
                > 0;
        }

        // Check if the job is marked as Single Enqueue
        public static bool IsSingleEnqueueJob(this Job job)
        {
            return job.Method.GetCustomAttributes(typeof(SingleEnqueueJobAttribute), false).Length
                > 0;
        }

        // Get the job unique ID lock key for lock checking
        public static string GetJobUniqueIdLockKey(this Job job)
        {
            return $"{job.GetJobUniqueId()}:lock";
        }

        // Get the main job unique ID of the job
        public static string GetJobUniqueId(this Job job)
        {
            return $"jobuniqueid:{job.GetJobUnique()}";
        }

        public static string GetJobUniqueIdWithParamHashCode(this Job job)
        {
            return $"jobuniqueid:{job.GetJobUniqueWithParamHashCode()}";
        }

        // Check if the job has already been enqueued
        public static bool IsAlreadyEnqueued(this Job job, IStorageConnection connection)
        {
            var jobUniqueIdData = connection.GetAllEntriesFromHash(job.GetJobUniqueId());
            return jobUniqueIdData != null && jobUniqueIdData.ContainsKey("Timestamp");
        }

        // Add timestamp when the job is enqueued
        public static void MarkAsEnqueued(this Job job, IStorageConnection connection)
        {
            connection.SetRangeInHash(
                job.GetJobUniqueId(),
                new Dictionary<string, string>
                {
                    {
                        "Timestamp",
                        DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                    },
                }
            );
        }

        // Remove the enqueue mark after the job is completed
        public static void RemoveEnqueueMark(this Job job, IStorageConnection connection)
        {
            using (var transaction = connection.CreateWriteTransaction())
            {
                transaction.RemoveHash(job.GetJobUniqueId());
                transaction.Commit();
            }
        }

        // Add job unique ID if it doesn't exist
        public static bool MarkAsExecuting(
            this Job job,
            IStorageConnection connection,
            ILogger logger,
            TimeSpan lockTimeout,
            TimeSpan jobUniqueIdTimeout
        )
        {
            logger.LogInformation("Adding job unique ID for job '{JobName}'...", job.Method.Name);

            using (connection.AcquireDistributedLock(job.GetJobUniqueIdLockKey(), lockTimeout))
            {
                var jobUniqueIdData = connection.GetAllEntriesFromHash(job.GetJobUniqueId());

                if (
                    jobUniqueIdData is not null
                    && jobUniqueIdData.ContainsKey("Timestamp")
                    && DateTimeOffset.TryParseExact(
                        jobUniqueIdData["Timestamp"],
                        "o",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var timestamp
                    )
                    && DateTimeOffset.UtcNow <= timestamp.Add(jobUniqueIdTimeout)
                )
                {
                    logger.LogInformation(
                        "Job Unique ID for job '{JobName}' already exists, skipping...",
                        job.Method.Name
                    );

                    return false;
                }
                logger.LogInformation(
                    "Job Unique ID for job '{JobName}' does not exist, adding...",
                    job.Method.Name
                );
                connection.SetRangeInHash(
                    job.GetJobUniqueId(),
                    new Dictionary<string, string>
                    {
                        {
                            "Timestamp",
                            DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                        },
                    }
                );
                return true;
            }
        }

        // Remove job unique ID after the job is completed
        public static void RemoveExecutingMark(
            this Job job,
            IStorageConnection connection,
            ILogger logger,
            TimeSpan lockTimeout
        )
        {
            logger.LogInformation("Removing job unique ID for job '{JobName}'...", job.Method.Name);

            using (connection.AcquireDistributedLock(job.GetJobUniqueIdLockKey(), lockTimeout))
            using (var transaction = connection.CreateWriteTransaction())
            {
                transaction.RemoveHash(job.GetJobUniqueId());
                transaction.Commit();

                logger.LogInformation(
                    "Job Unique ID for job '{JobName}' removed...",
                    job.Method.Name
                );
            }
        }

        private static string GetJobUnique(this Job job)
        {
            if (job.Type == null || job.Method == null)
            {
                return string.Empty;
            }
            var parameters = job.Args is not null ? string.Join(".", job.Args) : string.Empty;
            return $"{job.Type.FullName}.{parameters}";
        }

        private static string GetJobUniqueWithParamHashCode(this Job job)
        {
            if (job.Type == null || job.Method == null)
            {
                return string.Empty;
            }
            var parameters = job.Args is not null
                ? string.Join(
                    ".",
                    job.Args.Select(x =>
                    {
                        if (x is null)
                            return x;

                        return x.GetHashCode();
                    })
                )
                : string.Empty;
            return $"{job.Type.FullName}.{parameters}";
        }
    }
}
