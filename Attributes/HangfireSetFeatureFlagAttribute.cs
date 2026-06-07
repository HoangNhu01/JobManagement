using Hangfire.Common;
using Hangfire.Server;

namespace Api.JobManagement.Attributes
{
    public class HangfireSetFeatureFlagAttribute : JobFilterAttribute, IServerFilter
    {
        public void OnPerformed(PerformedContext context) { }

        /// <summary>
        /// Sets the Hangfire feature flag for the job being performed.
        /// </summary>
        /// <param name="context"></param>
        public void OnPerforming(PerformingContext context)
        {
            return;
        }
    }
}
