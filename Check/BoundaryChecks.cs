using PasteLens;
using System.Xml.Linq;
internal static class BoundaryChecks
{
    public static int Run()
    {
        int count = 0, fail = 0;
        void Require(bool ok, string label) { count++; if (!ok) { fail++; Console.Error.WriteLine("FAIL " + label); } }
        bool Reject(string text, Target target)
        {
            try { Writer.Make(text, target); return false; } catch (ArgumentException) { return true; }
        }
        var max = new string('x', Reader.MaxInput);
        foreach (var mode in Enum.GetValues<Target>())
        {
            Require(Reject(max + "x", mode), "oversize " + mode);
            Require(Reject(new string('\n', 10000), mode), "too many lines " + mode);
            Require(Reject("# broken\ud800", mode), "unpaired " + mode);
            Require(Reject("A\0B", mode), "embedded NUL " + mode);
            if (mode != Target.Excel) Require(Writer.Make(max, mode).Text == max, "valid limit " + mode);
        }
        var row = string.Join("\t", Enumerable.Repeat("x", 100));
        var grid = string.Join("\n", Enumerable.Repeat(row, 110));
        string two = grid + "\n\n" + grid;
        Require(Reject(two, Target.Word), "aggregate cell limit");
        Require(Reject(two, Target.Excel), "spreadsheet aggregate limit");
        Require(Writer.Make(two, Target.Original).Text == two, "literal mode distinct from grid limits");
        Require(Reject(new string('\t', 128), Target.Excel), "column limit");
        Require(Writer.Make(new string('\t', 127), Target.Excel).Text.Length == 127, "128 blank columns");
        Require(Reject("# title\uffff", Target.Word) && Reject("invalid\ufffe", Target.Word), "noncharacters in HTML");
        Require(Writer.Make("source\uffff", Target.Original).Text == "source\uffff", "preserve unsupported literal");
        Require(Reject("a\u0007b", Target.Word), "control sequence");
        Require(Automatic.Convert("# x\u0007", Target.Word) == null, "native unsupported controls");
        Require(Automatic.Convert("# " + new string('a', 11998), Target.Word) != null, "automatic threshold");
        Require(Automatic.Convert("# " + new string('a', 11999), Target.Word) == null, "automatic cutoff");
        Require(Writer.Make("_emphasis_ and snake_case_value", Target.Word).Html!.Contains("<em>emphasis</em> and snake_case_value"), "standard emphasis and embedded underscores");
        Require(Writer.Make("x_y_z and __private__field", Target.Plain).Text == "x_y_z and __private__field", "literal identifiers");
        var malformed = new[] { "a<iframe src='x'>b", "<svg onload='no'/>", "<img src=x>", "[x](data:text/html,hi)", "[x](javascript:x)", "[x](https://foo.org/\"a)", "<a href='xx'>x</a>" };
        foreach (var item in malformed)
        {
            var doc = XElement.Parse("<doc>" + Writer.Make(item, Target.Word).Html + "</doc>");
            Require(!doc.Descendants().Any(x => x.Name.LocalName is "script" or "a" or "iframe" or "svg" or "img"), "inactive source");
        }
        foreach (char symbol in new[] { '|', '*', '[', '_', ':', '`', '<' })
        {
            var text = new string(symbol, 199999);
            var p = Writer.Make(text, Target.Word);
            Require(p.Html!.Length < 2000000 && p.Text.Length <= text.Length, "repeated " + symbol);
        }
        Console.WriteLine($"Boundary checks {count - fail}/{count} passed");
        if (fail != 0) throw new InvalidOperationException("BoundaryChecks regression");
        return count;
    }
}
