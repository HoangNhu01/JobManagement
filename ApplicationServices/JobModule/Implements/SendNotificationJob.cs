using Api.JobManagement.ApplicationServices.JobModule.Abstracts;
using Api.JobManagement.Common.Constants.Hangfire;
using Hangfire;

namespace Api.JobManagement.ApplicationServices.JobModule.Implements
{
    public class SendNotificationJob() : IScheduledJob
    {
        public string Id => nameof(SendNotificationJob);

        public string TimeConfig => "*/5 * * * *";

        [Queue(HangfireQueues.Email)]
        public async Task Execute(string? jsonParameters = null, params object[] args) { }
    }
}
