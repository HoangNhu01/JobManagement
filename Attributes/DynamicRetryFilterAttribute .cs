using Hangfire.Common;
using Hangfire.States;

namespace Api.JobManagement.Attributes
{
    public class DynamicRetryFilterAttribute : JobFilterAttribute, IElectStateFilter
    {
        public void OnStateElection(ElectStateContext context)
        {
            var failedState = context.CandidateState as FailedState;
            // Nếu không phải là trạng thái Failed thì không cần xử lý
            if (failedState is null)
                return;

            using (
                context.Connection.AcquireDistributedLock(
                    context.BackgroundJob.Job.GetJobUniqueIdWithParamHashCode(),
                    TimeSpan.FromSeconds(30)
                )
            )
            {
                // Lấy tham số job từ JobArguments là 1 mảng số retryTime
                List<int> retryTimes = context.GetJobParameter<List<int>>("RetryTimes");
                if (retryTimes is null || retryTimes.Count == 0)
                    return;

                // Lấy số lần retry
                int currentRetryCount = context.GetJobParameter<int>("RetryCount");

                if (currentRetryCount < retryTimes.Count)
                {
                    // Retry bằng cách chuyển lại job về trạng thái Enqueued
                    context.CandidateState = new ScheduledState(
                        TimeSpan.FromSeconds(retryTimes[currentRetryCount])
                    )
                    {
                        Reason = $"Retry attempt {currentRetryCount + 1} of {retryTimes.Count}",
                    }; // delay 5s
                    currentRetryCount += 1;
                    // Cập nhật số lần retry vào JobArguments
                    context.SetJobParameter("RetryCount", currentRetryCount);
                }
                else
                {
                    // Nếu đã retry hết số lần quy định thì chuyển sang trạng thái Failed
                    context.CandidateState = failedState;
                }
            }
        }
    }
}
