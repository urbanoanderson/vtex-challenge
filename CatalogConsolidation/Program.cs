using CatalogConsolidation.CLI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogConsolidation;

/// <summary>
/// Provides the application entry point.
/// </summary>
public static class Program
{
    /// <summary>
    /// Starts the catalog consolidation console application.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    public static int Main(string[] args)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging(builder =>
        {
            builder.AddSimpleConsole();
        });
        services.AddSingleton<ConsoleApplication>();

        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        ConsoleApplication application = serviceProvider.GetRequiredService<ConsoleApplication>();
        return application.Run(args);
    }
}
