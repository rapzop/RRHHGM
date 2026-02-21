using System.Globalization;

namespace RRHHGM.Components.Reportes
{
    public sealed class TableResult
    {
        public string Title { get; set; } = string.Empty;
        public List<string> Columns { get; set; } = new();
        public List<List<string>> Rows { get; set; } = new();

        public string ToCsv(char sep = ',')
        {
            string Esc(string? s)
            {
                s ??= string.Empty;
                if (s.Contains('"') || s.Contains(sep) || s.Contains('\n') || s.Contains('\r'))
                    return '"' + s.Replace("\"", "\"\"") + '"';
                return s;
            }

            var lines = new List<string>();
            lines.Add(string.Join(sep, Columns.Select(Esc)));
            foreach (var r in Rows)
                lines.Add(string.Join(sep, r.Select(Esc)));
            return string.Join("\r\n", lines);
        }
    }

    public static class TableResultHelpers
    {
        public static string ToText(object? v)
        {
            if (v is null || v is DBNull) return string.Empty;

            var cr = new CultureInfo("es-CR");

            return v switch
            {
                DateTime dt => dt.ToString("dd/MM/yyyy", cr),
                DateOnly d => d.ToString("dd/MM/yyyy", cr),
                TimeOnly t => t.ToString("HH:mm", cr),
                TimeSpan ts => new DateTime(ts.Ticks).ToString("HH:mm", cr),
                decimal m => m.ToString("N2", cr),
                double d2 => d2.ToString("N2", cr),
                float f => f.ToString("N2", cr),
                int i => i.ToString(cr),
                long l => l.ToString(cr),
                byte[] b when b.Length > 0 => ((char)b[0]).ToString(),
                _ => Convert.ToString(v, cr) ?? string.Empty
            };
        }
    }
}
