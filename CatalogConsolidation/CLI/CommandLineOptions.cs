namespace CatalogConsolidation.CLI;

/// <summary>
/// Represents command-line overrides accepted by the application.
/// </summary>
public sealed class CommandLineOptions
{
    public string? InputJson { get; set; }
    public string? InputDb { get; set; }
    public string? OutputDb { get; set; }
    public int? BatchSize { get; set; }
    public bool? NormalizeProductNames { get; set; }
    public bool? ConsolidateMarketplaceProducts { get; set; }
    public string? MarketplaceName { get; set; }
    public string? LogLevel { get; set; }
    public bool? EnableFileLogging { get; set; }
    public string? LogFile { get; set; }
    public int? LogFileRetainedFiles { get; set; }

    /// <summary>
    /// Parses supported command-line overrides.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>The parsed overrides and positional paths.</returns>
    /// <exception cref="ArgumentException">Thrown for unsupported or malformed arguments.</exception>
    public static CommandLineOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        CommandLineOptions options = new();
        List<string> positional = [];

        for (int index = 0; index < args.Length; index++)
        {
            string argument = args[index];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(argument);
                continue;
            }

            switch (argument)
            {
                case "--input-json":
                    options.InputJson = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--input-db":
                    options.InputDb = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--output-db":
                    options.OutputDb = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--batch-size":
                    if (!int.TryParse(ReadRequiredValue(args, ref index, argument), out int batchSize))
                    {
                        throw new ArgumentException("--batch-size requires an integer value.");
                    }
                    options.BatchSize = batchSize;
                    break;
                case "--normalize-product-names":
                    options.NormalizeProductNames = ReadBoolean(args, ref index, argument);
                    break;
                case "--consolidate-marketplace-products":
                    options.ConsolidateMarketplaceProducts = ReadBoolean(args, ref index, argument);
                    break;
                case "--marketplace-name":
                    options.MarketplaceName = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--log-level":
                    options.LogLevel = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--enable-file-logging":
                    options.EnableFileLogging = ReadBoolean(args, ref index, argument);
                    break;
                case "--log-file":
                    options.LogFile = ReadRequiredValue(args, ref index, argument);
                    break;
                case "--log-file-retained-files":
                    if (!int.TryParse(ReadRequiredValue(args, ref index, argument), out int retainedFiles))
                    {
                        throw new ArgumentException("--log-file-retained-files requires an integer value.");
                    }
                    options.LogFileRetainedFiles = retainedFiles;
                    break;
                default:
                    throw new ArgumentException($"Unsupported argument: {argument}");
            }
        }

        if (positional.Count > 2)
        {
            throw new ArgumentException("Expected at most two positional paths: input-json and input-db.");
        }

        options.InputJson ??= positional.Count > 0 ? positional[0] : null;
        options.InputDb ??= positional.Count > 1 ? positional[1] : null;
        return options;
    }

    private static string ReadRequiredValue(string[] args, ref int index, string argument)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"{argument} requires a value.");
        }

        index++;
        if (string.IsNullOrWhiteSpace(args[index]))
        {
            throw new ArgumentException($"{argument} requires a value.");
        }

        return args[index];
    }

    private static bool ReadBoolean(string[] args, ref int index, string argument)
    {
        string value = ReadRequiredValue(args, ref index, argument);
        if (!bool.TryParse(value, out bool result))
        {
            throw new ArgumentException($"{argument} requires true or false.");
        }

        return result;
    }
}
