using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Data;

public static class SqliteErrors
{
    private const int PrimaryKeyViolation = 1555;
    private const int UniqueViolation = 2067;

    public static bool IsUniqueViolation(SqliteException exception) =>
        exception.SqliteExtendedErrorCode is PrimaryKeyViolation or UniqueViolation;
}
