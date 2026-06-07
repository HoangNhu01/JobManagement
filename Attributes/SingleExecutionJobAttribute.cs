using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hangfire.Common;

namespace Api.JobManagement.Attributes
{
    public class SingleExecutionJobAttribute : JobFilterAttribute
    {
    }
}
