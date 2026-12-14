using System.Text;
using CatalogConsolidation.ImportService.Input;
using CatalogConsolidation.Models;

namespace CatalogConsolidation.Tests.ImportService.Input;

/// <summary>
/// Tests bounded JSON product batch reading and validation.
/// </summary>
[TestClass]
public sealed class JsonProductReaderTests
{
    private const string ValidId = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d";
    private const string ValidSellerName = "Seller One";
    private const string ValidName = "Test Product";

    /// <summary>
    /// Verifies batch size one yields individual complete entries.
    /// </summary>
    [TestMethod]
    [Description("A batch size of one should yield each complete entry separately.")]
    public async Task ReadBatchesAsync_BatchSizeOne_YieldsOneEntryPerBatch()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"{{ValidName}}"},{"Id":"b2c3d4e5-f6a7-4b5c-9d0e-1f2a3b4c5d6e","SellerName":"Seller Two","Name":"Second Product"}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 1);

        Assert.HasCount(2, batches);
        Assert.HasCount(1, batches[0]);
        Assert.HasCount(1, batches[1]);
    }

    /// <summary>
    /// Verifies exact, partial, and empty batch behavior.
    /// </summary>
    [TestMethod]
    [Description("Batch size two should yield exact and partial final batches.")]
    public async Task ReadBatchesAsync_ThreeEntriesAndBatchSizeTwo_YieldsPartialFinalBatch()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"{{ValidId}}","SellerName":"Seller One","Name":"One"},{"Id":"b2c3d4e5-f6a7-4b5c-9d0e-1f2a3b4c5d6e","SellerName":"Seller Two","Name":"Two"},{"Id":"c3d4e5f6-a7b8-4c5d-0e1f-2a3b4c5d6e7f","SellerName":"Seller Three","Name":"Three"}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 2);

        Assert.HasCount(2, batches);
        Assert.HasCount(2, batches[0]);
        Assert.HasCount(1, batches[1]);
    }

    /// <summary>
    /// Verifies an empty array yields no batches.
    /// </summary>
    [TestMethod]
    [Description("An empty JSON array should produce no batches.")]
    public async Task ReadBatchesAsync_EmptyArray_YieldsNoBatches()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream("[]");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 2);

        Assert.IsEmpty(batches);
    }

    /// <summary>
    /// Verifies missing required fields report the exact record and field.
    /// </summary>
    [TestMethod]
    [DataRow("\"Name\":\"Test\"", "Id")]
    [DataRow("\"Id\":\"a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d\",\"Name\":\"Test\"", "SellerName")]
    [DataRow("\"Id\":\"a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d\",\"SellerName\":\"Seller\"", "Name")]
    [Description("A missing required field should identify record one and the field.")]
    public async Task ReadBatchesAsync_MissingRequiredField_SkipsAndReportsValidationError(
        string recordJson,
        string expectedField)
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream($"[{{{recordJson}}}]");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 1);

        Assert.IsEmpty(batches);
        Assert.HasCount(1, reader.ValidationErrors);
        Assert.AreEqual(1, reader.ValidationErrors[0].RecordNumber);
        Assert.AreEqual(expectedField, reader.ValidationErrors[0].FieldName);
    }

    /// <summary>
    /// Verifies whitespace required values are rejected.
    /// </summary>
    [TestMethod]
    [Description("Whitespace-only required values should fail at the field name.")]
    public async Task ReadBatchesAsync_WhitespaceName_SkipsAndReportsValidationError()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"   "}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 1);

        Assert.IsEmpty(batches);
        Assert.AreEqual("Name", reader.ValidationErrors[0].FieldName);
    }

    /// <summary>
    /// Verifies malformed GUID text is rejected.
    /// </summary>
    [TestMethod]
    [Description("Malformed GUID text should report the Id field.")]
    public async Task ReadBatchesAsync_MalformedGuid_SkipsAndReportsValidationError()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            """[{"Id":"not-a-guid","SellerName":"Seller","Name":"Product"}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 1);

        Assert.IsEmpty(batches);
        Assert.AreEqual(1, reader.ValidationErrors[0].RecordNumber);
        Assert.AreEqual("Id", reader.ValidationErrors[0].FieldName);
    }

    /// <summary>
    /// Verifies null optional fields are accepted.
    /// </summary>
    [TestMethod]
    [Description("Null Brand and Category values should be accepted.")]
    public async Task ReadBatchesAsync_NullOptionalFields_ReturnsNullValues()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"{{ValidName}}","Brand":null,"Category":null}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 1);

        Assert.IsNull(batches[0][0].Brand);
        Assert.IsNull(batches[0][0].Category);
    }

    /// <summary>
    /// Verifies an invalid entry does not prevent a later entry from being read.
    /// </summary>
    [TestMethod]
    [Description("A malformed record should be skipped while later valid records continue.")]
    public async Task ReadBatchesAsync_InvalidThenValidRecord_SkipsAndContinues()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"not-a-guid","SellerName":"Seller","Name":"Invalid"},{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"{{ValidName}}"}]""");

        List<IReadOnlyList<ProductEntry>> batches = await ReadAll(reader, stream, batchSize: 2);

        Assert.HasCount(1, batches);
        Assert.HasCount(1, batches[0]);
        Assert.AreEqual(ValidName, batches[0][0].Name);
        Assert.HasCount(1, reader.ValidationErrors);
    }

    /// <summary>
    /// Verifies malformed JSON stops with a record location.
    /// </summary>
    [TestMethod]
    [Description("Malformed JSON should raise InvalidDataException with a record location.")]
    public async Task ReadBatchesAsync_MalformedJson_ThrowsInvalidDataException()
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream(
            $$"""[{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"{{ValidName}}""");

        InvalidDataException exception =
            await Assert.ThrowsExactlyAsync<InvalidDataException>(
                async () => _ = await ReadAll(reader, stream, batchSize: 1));

        StringAssert.Contains(exception.Message, "Record 1");
    }

    /// <summary>
    /// Verifies batch size validation.
    /// </summary>
    [DataRow(0)]
    [DataRow(-1)]
    [TestMethod]
    [Description("Non-positive batch sizes should be rejected.")]
    public async Task ReadBatchesAsync_NonPositiveBatchSize_ThrowsArgumentOutOfRangeException(
        int batchSize)
    {
        JsonProductReader reader = new();
        await using MemoryStream stream = CreateJsonStream("[]");

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            async () => _ = await ReadAll(reader, stream, batchSize));
    }

    /// <summary>
    /// Verifies the file overload streams a complete batch.
    /// </summary>
    [TestMethod]
    [Description("The file overload should open, read, and close a JSON file.")]
    public async Task ReadBatchesAsync_FilePath_YieldsBatch()
    {
        string filePath = Path.Combine(
            Path.GetTempPath(),
            $"ProductEntries-{Guid.NewGuid():N}.json");

        try
        {
            await File.WriteAllTextAsync(
                filePath,
                $$"""[{"Id":"{{ValidId}}","SellerName":"{{ValidSellerName}}","Name":"{{ValidName}}"}]""");
            JsonProductReader reader = new();

            List<IReadOnlyList<ProductEntry>> batches = [];
            await foreach (IReadOnlyList<ProductEntry> batch in
                reader.ReadBatchesAsync(filePath, batchSize: 1000))
            {
                batches.Add(batch);
            }

            Assert.HasCount(1, batches);
            Assert.HasCount(1, batches[0]);
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    private static MemoryStream CreateJsonStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json), writable: false);
    }

    private static async Task<List<IReadOnlyList<ProductEntry>>> ReadAll(
        JsonProductReader reader,
        Stream stream,
        int batchSize)
    {
        List<IReadOnlyList<ProductEntry>> batches = [];
        await foreach (IReadOnlyList<ProductEntry> batch in
            reader.ReadBatchesAsync(stream, batchSize))
        {
            batches.Add(batch);
        }

        return batches;
    }
}
