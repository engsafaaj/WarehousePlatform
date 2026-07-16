using System.Text;

namespace WarehousePlatform.BuildingBlocks.Application;

/// <summary>
/// Minimal, dependency-free CSV read/write. Write escapes formula-injection characters
/// (a leading =, +, -, @, tab, CR gets a leading apostrophe) per OWASP CSV-injection guidance.
/// </summary>
public static class Csv
{
    public static IReadOnlyList<string[]> Parse(string content)
    {
        var rows = new List<string[]>();
        var field = new StringBuilder();
        var current = new List<string>();
        var inQuotes = false;

        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                current.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n')
            {
                current.Add(field.ToString());
                field.Clear();
                rows.Add([.. current]);
                current.Clear();
            }
            else if (c != '\r')
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || current.Count > 0)
        {
            current.Add(field.ToString());
            rows.Add([.. current]);
        }

        return rows;
    }

    public static string Write(IEnumerable<string> headers, IEnumerable<IEnumerable<string?>> rows)
    {
        var builder = new StringBuilder();
        builder.Append(string.Join(',', headers.Select(Escape))).Append('\n');
        foreach (var row in rows)
        {
            builder.Append(string.Join(',', row.Select(Escape))).Append('\n');
        }

        return builder.ToString();
    }

    public static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        if (text.Contains('"') || text.Contains(',') || text.Contains('\n') || text.Contains('\r'))
        {
            text = "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return text;
    }
}
