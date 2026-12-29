using PasteLens;
if (args.Length != 1 || !Enum.GetNames<Target>().Contains(args[0], StringComparer.OrdinalIgnoreCase) || !Enum.TryParse<Target>(args[0], true, out var target) || !Enum.IsDefined(target))
{
    Console.Error.WriteLine("Use Plain | Word | Excel | WhatsApp | Markdown | Original, with UTF-8 stdin."); return 2;
}
try
{
    Console.InputEncoding = new System.Text.UTF8Encoding(false, true);
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    var buffer = new char[Reader.MaxInput + 1];
    int read = Console.In.ReadBlock(buffer, 0, buffer.Length);
    var data = Writer.Make(new string(buffer, 0, read), target);
    foreach (var note in data.Notes) Console.Error.WriteLine(note);
    Console.Write(data.Html == null ? data.Text : Writer.ClipboardHtml(data.Html)); return 0;
}
catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 1; }
