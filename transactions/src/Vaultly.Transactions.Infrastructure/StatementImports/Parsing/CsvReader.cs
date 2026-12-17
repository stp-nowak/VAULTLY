using System.Text;

namespace Vaultly.Transactions.Infrastructure.StatementImports.Parsing;

internal static class CsvReader
{
    /// <summary>Splits RFC 4180 text: a quoted field may hold separators, doubled quotes and line breaks.</summary>
    public static List<CsvRecord> Read(string text, char separator)
    {
        var records = new List<CsvRecord>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var (line, startLine, quoted) = (1, 1, false);

        void EndField()
        {
            fields.Add(field.ToString());
            field.Clear();
        }

        void EndRecord()
        {
            EndField();
            records.Add(new CsvRecord(startLine, [.. fields]));
            fields.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (character == '\n')
            {
                line++;
            }

            if (quoted)
            {
                if (character != '"')
                {
                    field.Append(character);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                }
            }
            else if (character == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (character == separator)
            {
                EndField();
            }
            else if (character == '\n')
            {
                EndRecord();
                startLine = line;
            }
            else if (character != '\r')
            {
                field.Append(character);
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            EndRecord();
        }

        return records;
    }
}
