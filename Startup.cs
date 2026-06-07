using System.Data;
using System.Reflection;
using Api.JobManagement.ApplicationServices.JobModule.Abstracts;
using Api.JobManagement.Attributes;
using Api.JobManagement.Common.Constants.Hangfire;
using Api.JobManagement.Middlewares;
using Api.JobManagement.Model;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.InMemory;
using Hangfire.Oracle.Core;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Api.JobManagement
{
    public class Startup(IConfiguration configuration)
    {
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddControllers();
            services.AddEndpointsApiExplorer();

            var connectionString =
                configuration.GetConnectionString("HangfireConnection")
                ?? throw new InvalidOperationException(
                    "Connection string 'HangfireConnection' not found."
                );
            services.AddHangfire(
                (serviceProvider, configuration) =>
                {
                    configuration
                        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                        .UseSerilogLogProvider()
                        .UseSimpleAssemblyNameTypeSerializer()
                        .UseRecommendedSerializerSettings()
                        .UseStorage(
                            new SqlServerStorage(
                                connectionString,
                                new SqlServerStorageOptions
                                {
                                    QueuePollInterval = TimeSpan.FromSeconds(2),
                                    JobExpirationCheckInterval = TimeSpan.FromMinutes(1),
                                    CountersAggregateInterval = TimeSpan.FromMinutes(5),
                                    PrepareSchemaIfNecessary = true,
                                    DashboardJobListLimit = 50000,
                                    TransactionTimeout = TimeSpan.FromSeconds(5),
                                    SchemaName = "Way4_Job",
                                }
                            )
                        )
#if DEBUG
                        .UseInMemoryStorage(
                            new InMemoryStorageOptions
                            {
                                MaxStateHistoryLength = 10, // default value
                                CommandTimeout = TimeSpan.FromHours(2), // default value
                                StringComparer = StringComparer.OrdinalIgnoreCase, // default value
                                MaxExpirationTime = TimeSpan.FromDays(7), // default value
                            }
                        )
#endif
                    ;
                    configuration.UseFilter(
                        new SingleExecutionJobFilter(
                            serviceProvider.GetRequiredService<ILogger<SingleExecutionJobFilter>>(),
                            TimeSpan.FromHours(1),
                            TimeSpan.FromMinutes(5)
                        )
                    );
                    configuration.UseFilter(
                        new SingleEnqueueJobFilter(
                            serviceProvider.GetRequiredService<ILogger<SingleEnqueueJobFilter>>(),
                            TimeSpan.FromHours(1),
                            TimeSpan.FromMinutes(10)
                        )
                    );
                    configuration.UseFilter(new AutomaticRetryAttribute { Attempts = 0 });
                    // Tất cả các job đều được log
                    configuration.UseFilter(new HangfireLogEverythingAttribute());
                    // Tất cả các job đều được set feature flag
                    configuration.UseFilter(new HangfireSetFeatureFlagAttribute());
                }
            );

            // Chỉ là ví dụ, cấu hình phù hợp thực tế
            services.AddHangfireServer(options =>
            {
                options.Queues = new[] { HangfireQueues.Critical };
                options.ServerName =
                    $"{configuration["Hangfire:CriticalServerName"]}_{Environment.MachineName}";
                options.WorkerCount = 10;
                options.ServerTimeout = TimeSpan.FromSeconds(10); // sau 30s không có heartbeat thì job bị thu hồi
            });

            services.AddHangfireServer(normalOptions =>
            {
                normalOptions.Queues = new[] { HangfireQueues.Default, HangfireQueues.Normal };
                normalOptions.ServerName =
                    $"{configuration["Hangfire:NormalServerName"]}_{Environment.MachineName}";
                normalOptions.WorkerCount = 20;
            });

            services.AddHangfireServer(emailOptions =>
            {
                emailOptions.Queues = new[] { HangfireQueues.Email };
                emailOptions.ServerName =
                    $"{configuration["Hangfire:EmailServerName"]}_{Environment.MachineName}";
                emailOptions.WorkerCount = 60;
            });

            services.AddScoped<JobLoader>();
            var jobAssemblies = configuration.GetSection("JobAssemblies").Get<List<string>>() ?? [];
            services.Scan(scan =>
                scan.FromApplicationDependencies()
                    .AddClasses(classes =>
                        classes.Where(type =>
                            jobAssemblies.Contains(type.Assembly.GetName().Name ?? string.Empty)
                            && (
                                typeof(IBackgroundJob).IsAssignableFrom(type)
                                || typeof(IScheduledJob).IsAssignableFrom(type)
                            )
                        )
                    )
                    .AsImplementedInterfaces()
                    .WithScopedLifetime()
            );

            services.AddSwaggerGen(c =>
            {
                var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                c.IncludeXmlComments(xmlPath);
                c.DocumentFilter<DocumentFilter>();
            });
        }

        public void Configure(
            IApplicationBuilder app,
            IWebHostEnvironment env,
            ILoggerFactory loggerFactory,
            IServiceProvider serviceProvider
        )
        {
            app.UseRouting();
            app.UseRequestResponseLoggingCustom();
            string hangfireDashboardPath = "/hangfire";
            app.UseHangfireDashboard(
                hangfireDashboardPath,
                new DashboardOptions
                {
                    AppPath = "/swagger",
                    DashboardTitle = "ISTS Job Dashboard",
                    Authorization = Array.Empty<IDashboardAuthorizationFilter>(),
                    IgnoreAntiforgeryToken = true, // <--This
                }
            );
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapGet(
                    "/",
                    async context =>
                    {
                        context.Response.Redirect(hangfireDashboardPath);
                        await Task.CompletedTask;
                    }
                );
            });

            using (var scope = app.ApplicationServices.CreateScope())
            {
                var jobLoader = scope.ServiceProvider.GetRequiredService<JobLoader>();
                jobLoader.LoadJobs();
            }
        }

        public class DocumentFilter : IDocumentFilter
        {
            public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
            {
                // Namespace bạn muốn giữ lại
                var targetNamespace = "JobManagement.Controller";
                var filteredPaths = new OpenApiPaths();

                foreach (var apiDescription in context.ApiDescriptions)
                {
                    var actionDescriptor =
                        apiDescription.ActionDescriptor as ControllerActionDescriptor;

                    if (
                        actionDescriptor is not null
                        && actionDescriptor.ControllerTypeInfo.Namespace == targetNamespace
                    )
                    {
                        var path = "/" + apiDescription.RelativePath?.TrimEnd('/');
                        if (swaggerDoc.Paths.TryGetValue(path, out var pathItem))
                        {
                            if (!filteredPaths.ContainsKey(path))
                                filteredPaths.Add(path, pathItem);
                        }
                    }
                }

                // Gán lại path đã lọc
                swaggerDoc.Paths = filteredPaths;

                // Optional: giữ lại schema liên quan đến JobScheduleRequest
                var schemasToKeep = new HashSet<string> { nameof(JobScheduleRequest) };
                var schemasToRemove = swaggerDoc.Components?.Schemas?.Keys.Where(schemaName =>
                    !schemasToKeep.Contains(schemaName)
                );
                if (schemasToRemove is not null)
                {
                    foreach (var schemaName in schemasToRemove)
                    {
                        swaggerDoc.Components?.Schemas?.Remove(schemaName);
                    }
                }
            }
        }
    }
}
