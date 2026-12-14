using CatalogConsolidation.Configuration;
using CatalogConsolidation.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;

namespace CatalogConsolidation.CLI;

/// <summary>
/// Parses command-line settings, validates them, and runs the console shell.
/// </summary>
public sealed class ConsoleApplication
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<ConsoleApplication> _logger;
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>
    /// Creates a console application.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="logger">Application logger.</param>
    /// <param name="loggerFactory">Logger factory used for optional file logging.</param>
    public ConsoleApplication(
        IConfiguration configuration,
        ILogger<ConsoleApplication> logger,
        ILoggerFactory loggerFactory)
    {
        _configuration = configuration;
        _logger = logger;
        _loggerFactory = loggerFactory;
    }

    /// <summary>
    /// Creates a console application for tests that do not provide a logger factory.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="logger">Application logger.</param>
    public ConsoleApplication(IConfiguration configuration, ILogger<ConsoleApplication> logger)
        : this(configuration, logger, LoggerFactory.Create(builder => builder.AddSimpleConsole()))
    {
    }

    /// <summary>
    /// Creates a console application from a configuration and logger factory.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="loggerFactory">Logger factory.</param>
    public ConsoleApplication(IConfiguration configuration, ILoggerFactory loggerFactory)
        : this(configuration, loggerFactory.CreateLogger<ConsoleApplication>(), loggerFactory)
    {
    }

    /// <summary>
    /// Runs the application synchronously.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    public int Run(string[] args)
    {
        return RunAsync(args).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Runs the application asynchronously.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    public async Task<int> RunAsync(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        CatalogImportOptions options;
        try
        {
            CommandLineOptions commandLineOptions = CommandLineOptions.Parse(args);
            options = MergeOptions(commandLineOptions);
        }
        catch (ArgumentException exception)
        {
            _logger.LogError("{Message}", exception.Message);
            Console.Error.WriteLine($"Invalid arguments: {exception.Message}");
            return ExitCodes.InvalidArguments;
        }

        ConfigureFileLogging(options);

        IReadOnlyList<string> errors = options.Validate();
        if (errors.Count > 0)
        {
            foreach (string error in errors)
            {
                _logger.LogError("{Error}", error);
                Console.Error.WriteLine(error);
            }

            return ExitCodes.InvalidInput;
        }

        try
        {
            CatalogDbContext context = new(options.OutputDatabasePath);
            CatalogDbMigration migration = new(context);
            migration.PrepareOutputDatabase(
                options.InputDatabasePath,
                options.OutputDatabasePath);
            migration.Migrate();

            CatalogRepository repository = new(context);
            await repository.RegisterMarketplaceProductsAsync(options.MarketplaceName);
        }
        catch (Exception exception) when (
            exception is IOException
            || exception is UnauthorizedAccessException
            || exception is SqliteException)
        {
            _logger.LogError(exception, "Database or I/O preparation failed.");
            Console.Error.WriteLine($"Database or I/O error: {exception.Message}");
            return ExitCodes.DatabaseOrIoError;
        }

        _logger.LogInformation(
            "Configuration valid. InputJson={InputJson}, InputDb={InputDb}, OutputDb={OutputDb}, BatchSize={BatchSize}, NormalizeNames={NormalizeNames}, Marketplace={Marketplace}",
            options.ProductEntryJsonPath,
            options.InputDatabasePath,
            options.OutputDatabasePath,
            options.BatchSize,
            options.NormalizeProductNames,
            options.MarketplaceName);

        Console.WriteLine("Catalog consolidation initialized successfully.");
        return ExitCodes.Success;
    }

    /// <summary>
    /// Merges appsettings with command-line overrides.
    /// </summary>
    /// <param name="commandLineOptions">Command-line override values.</param>
    /// <returns>The merged options.</returns>
    public CatalogImportOptions MergeOptions(CommandLineOptions commandLineOptions)
    {
        ArgumentNullException.ThrowIfNull(commandLineOptions);

        CatalogImportOptions options = new();
        _configuration.GetSection(CatalogImportOptions.SectionName).Bind(options);
        _configuration.GetSection("Logging").Bind(options);

        if (commandLineOptions.InputJson is not null)
        {
            options.ProductEntryJsonPath = commandLineOptions.InputJson;
        }

        if (commandLineOptions.InputDb is not null)
        {
            options.InputDatabasePath = commandLineOptions.InputDb;
        }

        if (commandLineOptions.OutputDb is not null)
        {
            options.OutputDatabasePath = commandLineOptions.OutputDb;
        }

        if (commandLineOptions.BatchSize is not null)
        {
            options.BatchSize = commandLineOptions.BatchSize.Value;
        }

        if (commandLineOptions.NormalizeProductNames is not null)
        {
            options.NormalizeProductNames = commandLineOptions.NormalizeProductNames.Value;
        }

        if (commandLineOptions.MarketplaceName is not null)
        {
            options.MarketplaceName = commandLineOptions.MarketplaceName;
        }

        if (commandLineOptions.LogLevel is not null)
        {
            options.LogLevel = commandLineOptions.LogLevel;
        }

        if (commandLineOptions.EnableFileLogging is not null)
        {
            options.EnableFileLogging = commandLineOptions.EnableFileLogging.Value;
        }

        if (commandLineOptions.LogFile is not null)
        {
            options.LogFilePath = commandLineOptions.LogFile;
        }

        if (commandLineOptions.LogFileRetainedFiles is not null)
        {
            options.LogFileRetainedFiles = commandLineOptions.LogFileRetainedFiles.Value;
        }

        return options;
    }

    private void ConfigureFileLogging(CatalogImportOptions options)
    {
        if (!options.EnableFileLogging)
        {
            return;
        }

        if (!Enum.TryParse(options.LogLevel, ignoreCase: true, out LogLevel logLevel)
            || logLevel is Microsoft.Extensions.Logging.LogLevel.None)
        {
            return;
        }

        LoggerConfiguration loggerConfiguration = new LoggerConfiguration()
            .MinimumLevel.Is(GetSerilogLevel(logLevel))
            .WriteTo.File(
                options.LogFilePath,
                rollingInterval: RollingInterval.Infinite,
                fileSizeLimitBytes: (long)options.LogFileMaxMegabytes * 1024 * 1024,
                retainedFileCountLimit: options.LogFileRetainedFiles);

        Serilog.Core.Logger fileLogger = loggerConfiguration.CreateLogger();
        _loggerFactory.AddProvider(new Serilog.Extensions.Logging.SerilogLoggerProvider(fileLogger, dispose: true));
    }

    private static LogEventLevel GetSerilogLevel(Microsoft.Extensions.Logging.LogLevel logLevel)
    {
        return logLevel switch
        {
            Microsoft.Extensions.Logging.LogLevel.Trace => LogEventLevel.Verbose,
            Microsoft.Extensions.Logging.LogLevel.Debug => LogEventLevel.Debug,
            Microsoft.Extensions.Logging.LogLevel.Information => LogEventLevel.Information,
            Microsoft.Extensions.Logging.LogLevel.Warning => LogEventLevel.Warning,
            Microsoft.Extensions.Logging.LogLevel.Error => LogEventLevel.Error,
            Microsoft.Extensions.Logging.LogLevel.Critical => LogEventLevel.Fatal,
            _ => LogEventLevel.Information
        };
    }
}
