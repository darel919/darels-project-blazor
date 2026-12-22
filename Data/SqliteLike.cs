using System.Text;

namespace dpOnDotnet.Data;

public static class SqliteLike
{
    public const string EscapeClause = "ESCAPE '\\'";

    public static string Contains(string term)
    {
        var builder = new StringBuilder(term.Length + 2).Append('%');
        foreach (var character in term)
        {
            if (character is '\\' or '%' or '_')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.Append('%').ToString();
    }
}
