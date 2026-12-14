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
    public static async Task<int> Main(string[] args)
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
        services.AddSingleton<CatalogConsolidation.Data.CatalogDbContext>(_ =>
            new CatalogConsolidation.Data.CatalogDbContext("temp/catalog.output.db"));
        services.AddSingleton<CatalogConsolidation.Data.CatalogDbMigration>();
        services.AddSingleton<CatalogConsolidation.Data.ICatalogRepository, CatalogConsolidation.Data.CatalogRepository>();
        services.AddSingleton<CatalogConsolidation.ImportService.Input.IJsonProductReader, CatalogConsolidation.ImportService.Input.JsonProductReader>();
        services.AddSingleton<CatalogConsolidation.ImportService.Matching.ProductNameNormalizer>();
        services.AddSingleton<CatalogConsolidation.ImportService.Matching.ICatalogMatcher>(serviceProvider =>
            new CatalogConsolidation.ImportService.Matching.CatalogMatcher(
                serviceProvider.GetRequiredService<CatalogConsolidation.ImportService.Matching.ProductNameNormalizer>(),
                normalizeProductNames: serviceProvider
                    .GetRequiredService<IConfiguration>()
                    .GetValue<bool>("CatalogImport:NormalizeProductNames", true)));

        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        ConsoleApplication application = serviceProvider.GetRequiredService<ConsoleApplication>();
        return await application.RunAsync(args);
    }
}
