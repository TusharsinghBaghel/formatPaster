using PasteLens;

// Drive a state model that knows only what the user most recently copied. No expectation
// of byte-perfect conversion is derived from the production converter here.
internal static class RaceChecks
{
    public static int Run()
    {
        int tests = 0, failures = 0;
        void Check(bool pass, string name)
        {
            tests++;
            if (!pass && failures++ < 10) Console.Error.WriteLine("FAIL " + name);
        }
        var f = new Fake();
        var s = new Session(f, () => f.Time) { Enabled = true };
        s.Prepare();
        f.FailFocus = true;
        Check(!s.Prepare() && !s.Busy && f.Text == "# Heading", "failed focus probe must not pass prior destination text");
        var expired = new Fake { Text = "0001\t=1", Window = new(9, 81, "excel", 5) };
        var exp = new Session(expired, () => expired.Time) { Enabled = true };
        exp.Prepare();
        expired.Time = 20000;
        exp.Tick();
        string literal = expired.Text;
        Check(!exp.Prepare() && expired.Text == literal, "expired generated output is never guarded twice");
        expired.Text = "0002\t=2"; expired.Version++;
        Check(exp.Prepare() && expired.Text == "'0002\t'=2", "fresh source after expired lease");

        var fault = new Fake { Text = "0001\t-7", Window = new(8, 44, "excel", 5) };
        var failed = new Session(fault, () => fault.Time) { Enabled = true };
        failed.Prepare();
        fault.Fail = WriteState.Failed;
        failed.Tick(true);
        fault.Fail = null;
        string first = fault.Text;
        Check(!failed.Prepare() && fault.Text == first, "failed restoration must not cause double processing");

        var random = new Random(20261230);
        string[] contents = ["# Alpha", "| A | B |\n|-|-|\n| 001 | =2 |", "plain", "0001\t=2", "hello **there**", "-12", "## 中文", "```\nA | B\n```"];
        string[] apps = ["winword", "excel", "WhatsApp", "Notepad", "cmd", "Browser"];
        for (int trial = 0; trial < 128; trial++)
        {
            var fake = new Fake();
            var session = new Session(fake, () => fake.Time) { Enabled = true };
            string source = fake.Text;
            bool valid = true;
            int forwarded = 0, requests = 0;
            var relay = new PasteFlow(session, _ => { forwarded++; return random.Next(8) == 0 ? 1 : 0; });
            for (int step = 0; step < 100; step++)
            {
                fake.Time += random.Next(0, 270);
                switch (random.Next(10))
                {
                    case 0:
                    case 1:
                        fake.Owner = 900 + trial; fake.Version++; source = fake.Text = contents[random.Next(contents.Length)];
                        fake.Simple = random.Next(8) != 0; fake.Html = null;
                        break;
                    case 2:
                        fake.Window = new(random.Next(1, 6), (uint)random.Next(1, 8), apps[random.Next(apps.Length)], random.Next(1, 4));
                        break;
                    case 3: fake.Locked = !fake.Locked; break;
                    case 4:
                        session.Enabled = !session.Enabled;
                        if (!session.Enabled) session.Tick(true);
                        break;
                    case 5: session.Tick(); break;
                    case 6: session.Tick(true); break;
                    default:
                        requests++; relay.Relay(new(0, 256, 42), true); break;
                }
                // A user or another clipboard owner must never see an older source restored.
                if (fake.Owner != 101 && fake.Text != source) valid = false;
                if (!session.Busy && fake.Text != source) valid = false;
            }
            fake.Locked = false; session.Tick(true);
            Check(valid && fake.Text == source && !session.Busy && forwarded == requests, "state path " + trial);
        }
        Console.WriteLine($"Race checks {tests - failures}/{tests} passed including 128 × 100 transitions");
        if (failures != 0) throw new InvalidOperationException("RaceChecks regression");
        return tests;
    }
}
