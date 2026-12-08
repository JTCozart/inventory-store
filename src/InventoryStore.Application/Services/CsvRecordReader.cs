using System.Text;

namespace InventoryStore.Application.Services;

// Reads whole CSV records rather than lines, because a quoted value such as an address may span several lines.
public static class CsvRecordReader
{
    public static IEnumerable<IReadOnlyList<string>> Read(string text)
    {
        var record = new List<string>();
        var value = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r') continue;

            if (quoted)
            {
                if (c != '"') value.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') value.Append(text[++i]);
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == ',') TakeValue();
            else if (c == '\n')
            {
                TakeValue();
                yield return record;
                record = new List<string>();
            }
            else value.Append(c);
        }

        if (value.Length > 0 || record.Count > 0)
        {
            TakeValue();
            yield return record;
        }

        void TakeValue()
        {
            record.Add(value.ToString().Trim());
            value.Clear();
        }
    }
}
