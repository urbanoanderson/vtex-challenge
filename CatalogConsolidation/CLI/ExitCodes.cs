namespace CatalogConsolidation.CLI;

/// <summary>
/// Defines documented process exit codes.
/// </summary>
public static class ExitCodes
{
    public const int Success = 0;
    public const int InvalidInput = 2;
    public const int InvalidArguments = 2;
    public const int DatabaseOrIoError = 1;
    public const int DatabaseError = 1;
    public const int IOError = 1;
    public const int FatalError = 1;
}
