using System.Diagnostics;
using Microsoft.IO;

namespace Api.JobManagement.Middlewares
{
    public class RequestResponseLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger _logger;
        private readonly RecyclableMemoryStreamManager _recyclableMemoryStreamManager;

        public RequestResponseLoggingMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
        {
            _next = next;
            _logger = loggerFactory.CreateLogger<RequestResponseLoggingMiddleware>();
            _recyclableMemoryStreamManager = new();
        }

        public async Task Invoke(HttpContext context)
        {
            if (context.Request.Path.StartsWithSegments("/hangfire"))
            {
                await _next(context); // Bỏ qua middleware
                return;
            }
            await LogRequest(context);
            await LogResponse(context);
        }

        private async Task LogRequest(HttpContext context)
        {
            context.Request.EnableBuffering();
            var requestBody = await new StreamReader(context.Request.Body).ReadToEndAsync();
            context.Request.Body.Position = 0; // Reset stream để request tiếp tục đọc được

            var controller = context.Request.RouteValues["controller"];
            var action = context.Request.RouteValues["action"];

            _logger.LogInformation(
                $"[{controller}-{action}]---"
                    + $"[method:{context.Request.Method}, "
                    + $"client_ip:{context.Connection.RemoteIpAddress?.MapToIPv4().ToString()}, "
                    + $"path:{context.Request.Path} ]---"
                    + $"Request: {requestBody ?? "null"}"
            );
        }

        private async Task LogResponse(HttpContext context)
        {
            try
            {
                var originalBodyStream = context.Response.Body;

                await using var responseBody = _recyclableMemoryStreamManager.GetStream();
                context.Response.Body = responseBody;

                await _next(context);
                var controller = context.Request.RouteValues["controller"]?.ToString();
                var action = context.Request.RouteValues["action"]?.ToString();
                context.Response.Body.Seek(0, SeekOrigin.Begin);
                var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
                context.Response.Body.Seek(0, SeekOrigin.Begin);
                var activity = Activity.Current;

                _logger.LogInformation(
                    $"[{controller}-"
                        + $"{action}]---"
                        + $"[http_status:{context.Response.StatusCode}, "
                        + $"client_ip:{context.Connection.RemoteIpAddress?.MapToIPv4().ToString()}, "
                        + $"path:{context.Request.Path}]---"
                        + "Response: {text}",
                    text
                );

                await responseBody.CopyToAsync(originalBodyStream);
            }
            catch (Exception ex)
            {
                //_logger.LogError("LogResponse ex.Message : {0}", ex.Message);
                _logger.LogError("Exception-Message : {text}", ex.Message);
            }
        }
    }

    public static class RequestResponseLoggingMiddlewareExtensions
    {
        public static IApplicationBuilder UseRequestResponseLoggingCustom(
            this IApplicationBuilder builder
        )
        {
            return builder.UseMiddleware<RequestResponseLoggingMiddleware>();
        }
    }
}
