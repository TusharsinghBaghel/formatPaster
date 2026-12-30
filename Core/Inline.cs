using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PasteLens;

public static partial class Writer
{
    static readonly SearchValues<char> Markers = SearchValues.Create("`*_~[");
    static readonly Regex Parts = new(@"\*\*([^*]+)\*\*|__([^_]+)__|~~([^~]+)~~|\*([^*]+)\*|_([^_]+)_|\[([^\]]+)\]\((https?://[^()\s]+)\)", RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string H(string s) => WebUtility.HtmlEncode(s);
    static string Inline(string s, Target mode)
    {
        bool html = mode == Target.Word;
        string Raw(string x) => html ? H(x) : x;
        if (!s.AsSpan().ContainsAny(Markers)) return Raw(s);
        // No source HTML is trusted or rendered. Avoid turning syntax inside a pasted tag
        // or element into a second, active link.
        if (s.Contains('<') && s.Contains('>') && !s.Contains('`')) return Raw(s);
        if (!s.Contains('`')) return Decorate(s, mode);
        int start = 0, ticks = 0, body = 0;
        var output = new StringBuilder();
        for (int j = 0; j < s.Length;)
        {
            if (s[j] != '`') { j++; continue; }
            int first = j++;
            while (j < s.Length && s[j] == '`') j++;
            int run = j - first;
            if (ticks == 0)
            {
                if (first > 0 && s[first - 1] == '\\') continue;
                output.Append(Decorate(s[start..first], mode));
                ticks = run;
                body = j;
            }
            else if (ticks == run)
            {
                string code = s[body..first];
                output.Append(html ? $"<code>{H(code)}</code>" :
                    mode == Target.WhatsApp && !code.Contains('`') ? "`" + code + "`" : code);
                start = j;
                ticks = 0;
            }
        }
        return ticks != 0 ? Raw(s) : output.Append(Decorate(s[start..], mode)).ToString();
    }

    internal static bool LinkAllowed(string url)
    {
        // Preserve dubious or unusually long destinations as visible text.
        if (url.Length > 2048 || url.AsSpan().IndexOfAny("<>\"\\") >= 0 ||
            url.Contains("%00", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("%0a", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("%0d", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (Rune r in url.EnumerateRunes())
            if (Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format) return false;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
            uri.UserInfo.Length == 0 && uri.Host.Length > 0;
    }

    static string Decorate(string s, Target mode)
    {
        bool html = mode == Target.Word, chat = mode == Target.WhatsApp;
        string Raw(string x) => html ? H(x) : x;
        if (!s.AsSpan().ContainsAny(Markers) || s.Contains('<') && s.Contains('>')) return Raw(s);
        var result = new StringBuilder();
        int pos = 0;
        foreach (Match m in Parts.Matches(s))
        {
            result.Append(Raw(s[pos..m.Index]));
            pos = m.Index + m.Length;
            var g = m.Groups;
            if (m.Index > 0 && s[m.Index - 1] == '\\') { result.Append(Raw(m.Value)); continue; }
            if (g[6].Success)
            {
                string url = g[7].Value, label = g[6].Value;
                if (m.Index > 0 && s[m.Index - 1] == '!' || !LinkAllowed(url)) result.Append(Raw(m.Value));
                else if (html) result.Append($"<a href=\"{H(url)}\">{H(label)}</a>");
                else result.Append(label + " (" + url + ")");
                continue;
            }
            int k = g[1].Success ? 1 : g[2].Success ? 2 : g[3].Success ? 3 : g[4].Success ? 4 : 5;
            var (tag, token) = k switch { 3 => ("s", "~"), 4 or 5 => ("em", "_"), _ => ("strong", "*") };
            string value = g[k].Value;
            bool embedded = m.Index > 0 && char.IsLetterOrDigit(s[m.Index - 1]) ||
                pos < s.Length && char.IsLetterOrDigit(s[pos]);
            if (value.Trim() != value || embedded) result.Append(Raw(m.Value));
            else result.Append(html ? $"<{tag}>{H(value)}</{tag}>" : chat ? token + value + token : value);
        }
        return result.Append(Raw(s[pos..])).ToString();
    }
}
