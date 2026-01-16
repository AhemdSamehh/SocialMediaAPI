using Serilog;
using Serilog.Sinks.Elasticsearch;

namespace SocialMedia.WebApi.Middlewares
{
    public static class ServiceCollectionExtensions
    {
        public static IHostBuilder AddSerilogWithElastic(
   this IHostBuilder hostBuilder)
        {
            return hostBuilder.UseSerilog((context, loggerConfig) =>
            {
                loggerConfig
       .MinimumLevel.Information()
       .Enrich.FromLogContext()
       .Enrich.WithMachineName()
       .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
       .WriteTo.Console()
       .WriteTo.Elasticsearch(new ElasticsearchSinkOptions(
           new Uri(context.Configuration["ElasticConfiguration:Uri"]!))
       {
           AutoRegisterTemplate = true,

           IndexFormat =
               $"myapp-{context.HostingEnvironment.EnvironmentName.ToLower()}-{DateTime.UtcNow:yyyy-MM}",

           ModifyConnectionSettings = c =>
               c.BasicAuthentication("elastic", "1j_LL9roIhB1+LTVXlS3")
           .ServerCertificateValidationCallback((o, cert, chain, errors) => true),

           EmitEventFailure = EmitEventFailureHandling.WriteToSelfLog
                              | EmitEventFailureHandling.RaiseCallback,
           FailureCallback = ex =>
           {
               Console.Error.WriteLine("❌ ES sink failure:\n" + ex); // ex.ToString()
           }
       });
            });
        }
    }
}
