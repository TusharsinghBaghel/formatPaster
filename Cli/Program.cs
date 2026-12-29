using PasteLens;
if (args.Length != 1 || !Enum.TryParse<Target>(args[0], true, out var target) || !Enum.IsDefined(target))
{
    Console.Error.WriteLine("Use Plain | Word | Excel | WhatsApp | Markdown | Original, with UTF-8 stdin."); return 2;
}
try
{
    var data = Writer.Make(Console.In.ReadToEnd(), target);
    foreach (var note in data.Notes) Console.Error.WriteLine(note);
    Console.Write(data.Html == null ? data.Text : Writer.ClipboardHtml(data.Html)); return 0;
}
catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 1; }
