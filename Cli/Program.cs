using PasteLens;
bool xml = args.Length == 2 && args[0].Equals("Excel", StringComparison.OrdinalIgnoreCase) && args[1] == "--xml";
if (args.Length != 1 && !xml || !Enum.GetNames<Target>().Contains(args[0], StringComparer.OrdinalIgnoreCase) || !Enum.TryParse<Target>(args[0], true, out var target) || !Enum.IsDefined(target))
{
    Console.Error.WriteLine("Use Plain | Word | Excel [--xml] | WhatsApp | Markdown | Original, with UTF-8 stdin."); return 2;
}
try
{
    Console.InputEncoding = new System.Text.UTF8Encoding(false, true);
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    var buffer = new char[Reader.MaxInput + 1];
    int read = Console.In.ReadBlock(buffer, 0, buffer.Length);
    var data = Writer.Make(new string(buffer, 0, read), target);
    foreach (var note in data.Notes) Console.Error.WriteLine(note);
    Console.Write(xml ? data.SpreadsheetXml : data.Html == null ? data.Text : Writer.ClipboardHtml(data.Html)); return 0;
}
catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 1; }
