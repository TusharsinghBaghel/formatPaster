using PasteLens;
int count=0;
void Assert(bool ok,string label){count++;if(!ok)throw new Exception(label);}
Grid One(string s)=> (Grid)Reader.Read(s).Blocks.Single();
foreach(var s in new[]{"|A|B|\n|:-|---:|\n|1|2|","A | B\n---|---\n1|2","┌──┬──┐\n│A │B │\n├──┼──┤\n│1 │2 │\n└──┴──┘","+---+---+\n| A | B |\n+---+---+\n| 1 | 2 |\n+---+---+","A   B\n---  ---\n1   2"}){
    var g=One(s);Assert(g.Header&&g.Rows.Length==2&&g.Rows[1][1]=="2",s);
}
Assert(One("a\t\tb\n\tz\t").Rows[1].Length==3,"empty cells");
Assert(One("|a|b|\n|-|-|\n|`x|y`|a\\|b|").Rows[1].Length==2,"pipes");
Assert(One("Name    ID\n李    01\nAda  02").Inferred,"spacing");
Assert(Reader.Read("a  b\nb  c\nd  e",false).Blocks.Count==3,"disable");
Assert(Reader.Read("```md\n# T\n|a|b|\n```").Blocks.Single() is Code,"fence");
Assert(Reader.Read("a|b\n---|---\na|b|c").Blocks.Single() is Code,"ragged");
Assert(Reader.Read("\u001b[31m## Title\r\n- one").Blocks[0] is Line{Level:2},"ansi");
var rng=new Random(92);
for(int n=0;n<1000;n++){
    var values=Enumerable.Range(0,rng.Next(2,30)).Select(i=>"0"+rng.Next()).ToArray();
    var row=string.Join("\t",values);
    Assert(One(row+"\r\n"+row).Rows[1].SequenceEqual(values),"tsv");
}
Console.WriteLine($"Reader {count} passed");
var sample="# 東京 🚀\n**bold** *em* ~~gone~~ `code`\n[docs](https://example.org/)\n|ID|Name|\n|--|--|\n|001|<script>|";
var rich=Writer.Make(sample,Target.Word);
foreach(var snippet in new[]{"<h1 ","<strong>bold","<em>em","<s>gone","<code>code","<a href=","<th ","<td ","&lt;script&gt;"})Assert(rich.Html!.Contains(snippet),snippet);
Assert(!Writer.Make("[x](javascript:alert) <img src=x>",Target.Word).Html!.Contains("<a "),"unsafe");
Assert(Writer.Make(sample,Target.WhatsApp).Text.StartsWith("*東京 🚀*\r\n*bold* _em_ ~gone~ `code`"),"chat");
Assert(Writer.Make(sample,Target.Markdown).Text==sample,"markdown");
Assert(Writer.Make("A\tB\n001\t=1+1",Target.Excel).Text=="'A\t'B\r\n'001\t'=1+1","excel");
foreach(var v in new[]{"=1"," @SUM","-2","+9","\"=1","00001","١٢٣","12-03","1E99","'x","https://a.b","00000000000000000000001"})
    Assert(Writer.Make("A\tB\n"+v+"\t3",Target.Excel).Text.EndsWith("'"+v+"\t'3"),v);
for(int n=0;n<2000;n++){
    const string alphabet="a_`*#~|[]=:-\r\n\t  <>+中é😄";
    var s=new string(Enumerable.Range(0,rng.Next(300)).Select(_=>alphabet[rng.Next(alphabet.Length)]).ToArray());
    s=System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(s));
    var html=Writer.Make(s,Target.Word).Html!;
    var payload=Writer.ClipboardHtml(html);
    var bytes=System.Text.Encoding.UTF8.GetBytes(payload);
    var offsets=payload.Split("\r\n").Skip(1).Take(4).Select(x=>int.Parse(x.Split(':')[1])).ToArray();
    Assert(bytes.Length==offsets[1]&&System.Text.Encoding.UTF8.GetString(bytes[offsets[2]..offsets[3]])==html,"offset");
    foreach(var mode in new[]{Target.WhatsApp,Target.Plain,Target.Excel}){
        try{
            var text=Writer.Make(s,mode).Text;
            Assert(mode!=Target.Excel||text.Split('\r','\n','\t').All(v=>v==""||v.StartsWith("'")),"guard");
        }catch(ArgumentException)when(mode==Target.Excel && s.Contains('\t')){}
    }
}
Console.WriteLine($"Through render {count} passed");
for(int i=0;i<100;i++){
    foreach(string scenario in new[]{"off","unknown","rich","locked","delay","focus","new","ordinary","success","restoreLock","recopy","big","ragged","whatsapp","excel","notepad"}){
        var f=new Fake{Locked=scenario=="locked",Simple=scenario!="rich",Delay=scenario=="delay"?60:0,Switch=scenario=="focus",Change=scenario=="new"};
        var session=new Session(f,()=>f.Time){Enabled=scenario!="off"};
        if(scenario is "unknown" or "whatsapp" or "excel" or "notepad")f.Window=f.Window with{Name=scenario};
        if(scenario=="ordinary")f.Text="Hello";
        if(scenario=="big")f.Text="# "+new string('x',12000);
        if(scenario=="excel")f.Text="|A|B|\n|-|-|\n|01|=1|";
        if(scenario=="ragged")f.Text="A|B\n---|---\n1|2|3";
        string original=f.Text;
        bool prepared=session.Prepare();
        Assert(prepared==(scenario is "success" or "restoreLock" or "recopy" or "whatsapp" or "excel" or "notepad"),scenario);
        if(scenario is "unknown" or "off")Assert(f.Reads==0,"no read");
        if(!prepared){Assert(f.Writes==0,"bypass");continue;}
        Assert(!session.Prepare(),"nested");
        session.Tick();Assert(session.Busy,"early");
        if(scenario=="recopy"){f.Version++;f.Text="new";}
        f.Time+=1500;f.Locked=scenario=="restoreLock";session.Tick();
        if(f.Locked){Assert(session.Busy,"retry");f.Locked=false;session.Tick();}
        Assert(!session.Busy&&f.Text==(scenario=="recopy"?"new":original),"restore");
    }
}
Console.WriteLine($"Through adapter {count} passed");
