using System.Text.Json;
using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService.Input;

/// <summary>
/// Streams and validates JSON product entries in bounded batches.
/// </summary>
public sealed class JsonProductReader : IJsonProductReader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly List<ProductEntryValidationException> _validationErrors = [];

    /// <inheritdoc />
    public IReadOnlyList<ProductEntryValidationException> ValidationErrors => _validationErrors;

    /// <inheritdoc />
    public async IAsyncEnumerable<IReadOnlyList<ProductEntry>> ReadBatchesAsync(
        Stream input,
        int batchSize,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be greater than zero.");
        }

        List<ProductEntry> batch = new(batchSize);
        int recordNumber = 0;
        _validationErrors.Clear();

        await using IAsyncEnumerator<JsonElement> enumerator = JsonSerializer
            .DeserializeAsyncEnumerable<JsonElement>(input, SerializerOptions, cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            JsonElement element;
            try
            {
                if (!await enumerator.MoveNextAsync())
                {
                    break;
                }

                element = enumerator.Current;
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"Record {recordNumber + 1}: Malformed JSON: {exception.Message}",
                    exception);
            }

            cancellationToken.ThrowIfCancellationRequested();
            recordNumber++;

            try
            {
                ProductEntry entry = ConvertElement(element, recordNumber);
                batch.Add(entry);
            }
            catch (ProductEntryValidationException exception)
            {
                _validationErrors.Add(exception);
            }

            if (batch.Count == batchSize)
            {
                yield return batch.ToArray();
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            yield return batch.ToArray();
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<IReadOnlyList<ProductEntry>> ReadBatchesAsync(
        string filePath,
        int batchSize,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        await using FileStream stream = new(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

        await foreach (IReadOnlyList<ProductEntry> batch in ReadBatchesAsync(
            stream,
            batchSize,
            cancellationToken))
        {
            yield return batch;
        }
    }

    private static ProductEntry ConvertElement(JsonElement element, int recordNumber)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ProductEntryValidationException(
                recordNumber,
                "Record",
                "Each array item must be a JSON object.");
        }

        ProductEntry entry = new()
        {
            Id = ReadRequiredString(element, "Id", recordNumber),
            SellerName = ReadRequiredString(element, "SellerName", recordNumber),
            Name = ReadRequiredString(element, "Name", recordNumber),
            Brand = ReadOptionalString(element, "Brand", recordNumber),
            Category = ReadOptionalString(element, "Category", recordNumber)
        };

        entry.Validate(recordNumber);
        return entry;
    }

    private static string? ReadRequiredString(JsonElement element, string propertyName, int recordNumber)
    {
        if (!TryGetProperty(element, propertyName, out JsonElement value))
        {
            throw new ProductEntryValidationException(
                recordNumber,
                propertyName,
                $"The {propertyName} field is required.");
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ProductEntryValidationException(
                recordNumber,
                propertyName,
                $"The {propertyName} field must be a string.");
        }

        return value.GetString();
    }

    private static string? ReadOptionalString(JsonElement element, string propertyName, int recordNumber)
    {
        if (!TryGetProperty(element, propertyName, out JsonElement value)
            || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ProductEntryValidationException(
                recordNumber,
                propertyName,
                $"The {propertyName} field must be a string or null.");
        }

        return value.GetString();
    }

    private static bool TryGetProperty(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        if (element.TryGetProperty(propertyName, out value))
        {
            return true;
        }

        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
