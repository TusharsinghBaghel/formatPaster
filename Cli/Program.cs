using PasteLens;
bool xml = args.Length == 2 && args[0].Equals("Excel", StringComparison.OrdinalIgnoreCase) && args[1] == "--xml";
bool cfHtml = args.Length == 2 && args[0].Equals("Markdown", StringComparison.OrdinalIgnoreCase) && args[1] == "--cf-html";
if (args.Length != 1 && !xml && !cfHtml || !Enum.GetNames<Target>().Contains(args[0], StringComparer.OrdinalIgnoreCase) || !Enum.TryParse<Target>(args[0], true, out var target) || !Enum.IsDefined(target))
{
    Console.Error.WriteLine("Use Plain | Word | Excel [--xml] | WhatsApp | Markdown [--cf-html] | Original, with UTF-8 stdin."); return 2;
}
try
{
    Console.InputEncoding = new System.Text.UTF8Encoding(false, true);
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    if (cfHtml)
    {
        // Raw bytes are required to validate native UTF-8 fragment offsets.
        var bytes = new byte[MarkdownSource.MaxHtmlBytes + 1];
        using var input = Console.OpenStandardInput();
        int length = input.ReadAtLeast(bytes, bytes.Length, false);
        var clip = new Clip(new(1, 1), "", false, "Unicode + HTML", IncomingHtml: bytes[..length]);
        var output = PreviewContext.Render(clip, Target.Markdown, false, null);
        if (output == null) { Console.Error.WriteLine("Unsupported or malformed clipboard HTML."); return 1; }
        Console.Write(output.Text);
        return 0;
    }
    var buffer = new char[Reader.MaxInput + 1];
    int read = Console.In.ReadBlock(buffer, 0, buffer.Length);
    var data = Writer.Make(new string(buffer, 0, read), target);
    foreach (var note in data.Notes) Console.Error.WriteLine(note);
    Console.Write(xml ? data.SpreadsheetXml : data.Html == null ? data.Text : Writer.ClipboardHtml(data.Html)); return 0;
}
catch (System.Text.DecoderFallbackException) { Console.Error.WriteLine("Input must be valid UTF-8."); return 1; }
catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 1; }
