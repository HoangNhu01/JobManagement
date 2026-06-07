namespace Api.JobManagement.ApplicationServices.JobModule.Abstracts
{
    /// <summary>
    /// Represents a background job that can be executed.
    /// </summary>
    public interface IBackgroundJob
    {
        /// <summary>
        /// Gets the name of the background job.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Executes the background job with JSON parameters.
        /// </summary>
        /// <param name="jsonParameters">The parameters for the job in JSON format.</param>
        /// <param name="args"></param>
        Task Execute(string? jsonParameters, params object[] args);
    }
}
