<#
.SYNOPSIS
Generates SQLite and JSON seed files for manual catalog-import testing.

.PARAMETER ProductsCount
Number of distinct products in the generated Product table. Default: 100.

.PARAMETER JsonEntriesCount
Number of SellerProduct JSON objects in the generated JSON file. Default: 150.

.PARAMETER ExternalSellerCount
Number of distinct sellers in the JSON. Must be >= 1 and <= JsonEntriesCount.
Use 0 to default to JsonEntriesCount. Default: 0.

.PARAMETER AlreadyExistingProductsRatio
Ratio of valid JSON entries that reference products in the Product table.
Default: 0.8.

.PARAMETER MalformedJsonEntryRatio
Ratio of JSON entries that contain malformed data. Default: 0.05.
#>
[CmdletBinding()]
param(
    [ValidateRange(1, [int]::MaxValue)]
    [int]$ProductsCount = 100,

    [ValidateRange(1, [int]::MaxValue)]
    [int]$JsonEntriesCount = 150,

    [ValidateRange(0, [int]::MaxValue)]
    [int]$ExternalSellerCount = 0,

    [ValidateRange(0.0, 1.0)]
    [double]$AlreadyExistingProductsRatio = 0.8,

    [ValidateRange(0.0, 1.0)]
    [double]$MalformedJsonEntryRatio = 0.05
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$databaseTemplate = Join-Path $repositoryRoot "docs\catalog.sample.db"
$databaseOutput = Join-Path $repositoryRoot "temp\catalog.seed.db"
$jsonOutput = Join-Path $repositoryRoot "temp\ProductEntry.seed.json"

if ($ExternalSellerCount -eq 0) {
    $ExternalSellerCount = $JsonEntriesCount
}
if ($ExternalSellerCount -gt $JsonEntriesCount) {
    throw "ExternalSellerCount must be greater than or equal to 1 and less than or equal to JsonEntriesCount."
}
if (-not (Test-Path -LiteralPath $databaseTemplate)) {
    throw "Database template was not found: $databaseTemplate"
}

$nativeLibrary = Join-Path $env:LOCALAPPDATA "NuGet\Cache"
$nativeLibrary = Get-ChildItem -Path $env:USERPROFILE\.nuget\packages\sqlitepclraw.lib.e_sqlite3 -Filter e_sqlite3.dll -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like "*\win-x64\*" } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $nativeLibrary) {
    throw "The SQLite native library was not found in the local NuGet cache."
}

$escapedNativeLibrary = $nativeLibrary.Replace("\", "\\").Replace('"', '\"')
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class SeedSqlite
{
    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_open_v2(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string fileName,
        out IntPtr database,
        int flags,
        IntPtr vfs);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_exec(
        IntPtr database,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        IntPtr callback,
        IntPtr callbackArgument,
        out IntPtr error);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr sqlite3_errmsg(IntPtr database);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_close(IntPtr database);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr sqlite3_errstr(int result);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_prepare_v2(
        IntPtr database,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        int byteCount,
        out IntPtr statement,
        IntPtr tail);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_text(
        IntPtr statement,
        int index,
        IntPtr text,
        int byteCount,
        IntPtr destructor);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_step(IntPtr statement);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_reset(IntPtr statement);

    [DllImport("$escapedNativeLibrary", CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_finalize(IntPtr statement);
}
"@

$brands = @("Aperture", "Nova", "Summit", "Atlas", "Northstar", "Evergreen", "Vertex", "Pioneer", "Lumen", "Cascade", "Horizon", "Kinetic")
$productTypes = @("Wireless Mouse", "Mechanical Keyboard", "USB Hub", "Laptop Stand", "Bluetooth Speaker", "Portable Monitor", "Tablet", "Smart Camera", "Desk Lamp", "Fitness Tracker", "Travel Charger", "Storage Drive")
$categories = @("Accessories", "Electronics", "Computers", "Monitors", "Audio", "Smart Home", "Storage", "Fitness")
$random = [System.Random]::new()

$productNames = [string[]]::new($ProductsCount)
$productBrands = [string[]]::new($ProductsCount)
$productCategories = [string[]]::new($ProductsCount)
$usedProductNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
for ($productIndex = 0; $productIndex -lt $ProductsCount; $productIndex++) {
    $brand = $brands[$random.Next($brands.Count)]
    $productType = $productTypes[$random.Next($productTypes.Count)]
    $name = "$brand $productType $($random.Next(100, 9999))"
    $nameIndex = $productIndex
    while ($usedProductNames.Contains($name)) {
        $name = "$brand $productType $($random.Next(100, 9999))-$nameIndex"
    }
    $usedProductNames.Add($name) | Out-Null
    $productNames[$productIndex] = $name
    $productBrands[$productIndex] = $brand
    $productCategories[$productIndex] = $categories[$random.Next($categories.Count)]
}

$null = New-Item -ItemType Directory -Path (Split-Path -Parent $databaseOutput) -Force
Copy-Item -LiteralPath $databaseTemplate -Destination $databaseOutput -Force
Remove-Item -LiteralPath "$databaseOutput-wal", "$databaseOutput-shm" -Force -ErrorAction SilentlyContinue

$databaseHandle = [IntPtr]::Zero
$openResult = [SeedSqlite]::sqlite3_open_v2($databaseOutput, [ref]$databaseHandle, 2, [IntPtr]::Zero)
if ($openResult -ne 0) {
    throw "Could not open SQLite seed database."
}

try {
    $execCommands = @(
        "DELETE FROM SellerProduct;",
        "DELETE FROM Product;",
        "DELETE FROM sqlite_sequence WHERE name = 'Product' OR name = 'SellerProduct';",
        "BEGIN;"
    )
    foreach ($statement in $execCommands) {
        $errorPointer = [IntPtr]::Zero
        $result = [SeedSqlite]::sqlite3_exec($databaseHandle, $statement, [IntPtr]::Zero, [IntPtr]::Zero, [ref]$errorPointer)
        if ($result -ne 0) {
            throw "Could not prepare SQLite seed database (error $result)."
        }
    }

    $statementHandle = [IntPtr]::Zero
    $prepareResult = [SeedSqlite]::sqlite3_prepare_v2(
        $databaseHandle,
        "INSERT INTO Product (Name, Brand, Category) VALUES (?, ?, ?);",
        -1,
        [ref]$statementHandle,
        [IntPtr]::Zero)
    if ($prepareResult -ne 0) {
        throw "Could not prepare the Product insert statement."
    }

    try {
        for ($productIndex = 0; $productIndex -lt $ProductsCount; $productIndex++) {
            $values = @($productNames[$productIndex], $productBrands[$productIndex], $productCategories[$productIndex])
            $pointers = [IntPtr[]]::new(3)
            try {
                for ($valueIndex = 0; $valueIndex -lt $values.Count; $valueIndex++) {
                    $pointers[$valueIndex] = [Runtime.InteropServices.Marshal]::StringToCoTaskMemUTF8($values[$valueIndex])
                    $bindResult = [SeedSqlite]::sqlite3_bind_text(
                        $statementHandle,
                        $valueIndex + 1,
                        $pointers[$valueIndex],
                        -1,
                        [IntPtr]::Zero)
                    if ($bindResult -ne 0) {
                        throw "Could not bind a Product insert value."
                    }
                }
                $stepResult = [SeedSqlite]::sqlite3_step($statementHandle)
                if ($stepResult -ne 101) {
                    throw "Could not insert a Product row (SQLite result $stepResult)."
                }
                [SeedSqlite]::sqlite3_reset($statementHandle) | Out-Null
            } finally {
                for ($pointerIndex = 0; $pointerIndex -lt $pointers.Length; $pointerIndex++) {
                    if ($pointers[$pointerIndex] -ne [IntPtr]::Zero) {
                        [Runtime.InteropServices.Marshal]::FreeCoTaskMem($pointers[$pointerIndex])
                    }
                }
            }
        }
    } finally {
        [SeedSqlite]::sqlite3_finalize($statementHandle) | Out-Null
    }
    $commitError = [IntPtr]::Zero
    [SeedSqlite]::sqlite3_exec($databaseHandle, "COMMIT;", [IntPtr]::Zero, [IntPtr]::Zero, [ref]$commitError) | Out-Null
}
finally {
    [SeedSqlite]::sqlite3_close($databaseHandle) | Out-Null
}

$malformedCount = [int][Math]::Round($JsonEntriesCount * $MalformedJsonEntryRatio, [MidpointRounding]::AwayFromZero)
$validCount = $JsonEntriesCount - $malformedCount
$existingCount = [int][Math]::Round($validCount * $AlreadyExistingProductsRatio, [MidpointRounding]::AwayFromZero)
$existingIndexes = [System.Collections.Generic.HashSet[int]]::new()
while ($existingIndexes.Count -lt $existingCount) {
    $existingIndexes.Add($random.Next($validCount)) | Out-Null
}

function ConvertTo-JsonString([object]$Value) {
    return '"' + ([string]$Value).Replace('\', '\\').Replace('"', '\"').Replace("`r", '\r').Replace("`n", '\n').Replace("`t", '\t') + '"'
}

$utf8WithoutBom = [System.Text.UTF8Encoding]::new($false)
$jsonStream = [System.IO.File]::Create($jsonOutput)
$jsonWriter = [System.IO.StreamWriter]::new($jsonStream, $utf8WithoutBom)
$jsonWriter.NewLine = "`n"

try {
    $jsonWriter.Write("[")
    for ($index = 0; $index -lt $JsonEntriesCount; $index++) {
        if ($index -gt 0) {
            $jsonWriter.Write(",")
        }
        $jsonWriter.Write("`n  {")

        $sellerIndex = $random.Next($ExternalSellerCount)
        $seller = "Seller $($sellerIndex.ToString("D6"))"
        if ($index -lt $malformedCount) {
            $malformation = $random.Next(5)
            switch ($malformation) {
                0 {
                    $jsonWriter.Write("`n    ""Id"": ""not-a-guid"",")
                    $jsonWriter.Write("`n    ""SellerName"": " + (ConvertTo-JsonString $seller) + ",")
                    $jsonWriter.Write("`n    ""Name"": ""Malformed GUID Product"",")
                    $jsonWriter.Write("`n    ""Brand"": ""Test"",")
                    $jsonWriter.Write("`n    ""Category"": ""Malformed""")
                }
                1 {
                    $jsonWriter.Write("`n    ""SellerName"": " + (ConvertTo-JsonString $seller) + ",")
                    $jsonWriter.Write("`n    ""Name"": ""Missing Id Product"",")
                    $jsonWriter.Write("`n    ""Brand"": ""Test"",")
                    $jsonWriter.Write("`n    ""Category"": ""Malformed""")
                }
                2 {
                    $jsonWriter.Write("`n    ""Id"": " + (ConvertTo-JsonString ([Guid]::NewGuid().ToString("D"))) + ",")
                    $jsonWriter.Write("`n    ""Name"": ""Missing Seller Product"",")
                    $jsonWriter.Write("`n    ""Brand"": ""Test"",")
                    $jsonWriter.Write("`n    ""Category"": ""Malformed""")
                }
                3 {
                    $jsonWriter.Write("`n    ""Id"": " + (ConvertTo-JsonString ([Guid]::NewGuid().ToString("D"))) + ",")
                    $jsonWriter.Write("`n    ""SellerName"": " + (ConvertTo-JsonString $seller) + ",")
                    $jsonWriter.Write("`n    ""Name"": 123,")
                    $jsonWriter.Write("`n    ""Brand"": ""Test"",")
                    $jsonWriter.Write("`n    ""Category"": ""Malformed""")
                }
                default {
                    $jsonWriter.Write("`n    ""Id"": " + (ConvertTo-JsonString ([Guid]::NewGuid().ToString("D"))) + ",")
                    $jsonWriter.Write("`n    ""SellerName"": " + (ConvertTo-JsonString $seller) + ",")
                    $jsonWriter.Write("`n    ""Brand"": ""Test"",")
                    $jsonWriter.Write("`n    ""Category"": ""Malformed""")
                }
            }
        } else {
            $validIndex = $index - $malformedCount
            if ($existingIndexes.Contains($validIndex)) {
                $productIndex = $random.Next($ProductsCount)
                $name = $productNames[$productIndex]
                $brand = $productBrands[$productIndex]
                $category = $productCategories[$productIndex]
            } else {
                $brand = $brands[$random.Next($brands.Count)]
                $name = "$brand $($productTypes[$random.Next($productTypes.Count)]) $($random.Next(100, 9999))"
                $category = $categories[$random.Next($categories.Count)]
            }

            $jsonWriter.Write("`n    ""Id"": " + (ConvertTo-JsonString ([Guid]::NewGuid().ToString("D"))) + ",")
            $jsonWriter.Write("`n    ""SellerName"": " + (ConvertTo-JsonString $seller) + ",")
            $jsonWriter.Write("`n    ""Name"": " + (ConvertTo-JsonString $name) + ",")
            $jsonWriter.Write("`n    ""Brand"": " + (ConvertTo-JsonString $brand) + ",")
            $jsonWriter.Write("`n    ""Category"": " + (ConvertTo-JsonString $category))
        }
        $jsonWriter.Write("`n  }")
    }
    $jsonWriter.Write("`n]")
} finally {
    $jsonWriter.Dispose()
    $jsonStream.Dispose()
}

Write-Output "Created $databaseOutput"
Write-Output "Created $jsonOutput"
Write-Output "Products: $ProductsCount; JSON entries: $JsonEntriesCount; Sellers: $ExternalSellerCount; Malformed: $malformedCount"
