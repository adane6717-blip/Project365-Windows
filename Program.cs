using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Project365;

public record Exercise(string Name, string Type, int Seconds, string How);
public class Entry
{
    public DateTime When { get; set; }
    public DateTime Day { get; set; }
    public string Workout { get; set; }
    public int Seconds { get; set; }
    public List<string> Moves { get; set; }
}
public class Data
{
    public List<Entry> History { get; set; } = new();
    public Dictionary<string, string[]> Measurements { get; set; } = new();
    public double Volume { get; set; } = 0.6;
    public bool Mute { get; set; }
    public bool ReducedMotion { get; set; }
}

static class Plan
{
    static Exercise E(string n, string t, int s, string h) => new(n, t, s, h);
    static readonly Exercise StandCalf = E("Standing calf raises", "Calves", 120, "Rise high onto your toes, pause, lower slowly.");
    static readonly Exercise OneCalf = E("Single-leg calf raises", "Calves", 150, "Hold a wall. Switch legs at the halfway ding.");
    static readonly Exercise Squat = E("Bodyweight squats", "Legs", 180, "Hips back, chest up, knees follow toes.");
    static readonly Exercise Lunge = E("Reverse lunges", "Legs", 150, "Step back and lower gently. Alternate legs.");
    static readonly Exercise Split = E("Bulgarian split squats", "Legs", 180, "Rear foot on a stable surface. Switch at the ding.");
    static readonly Exercise Bridge = E("Glute bridges", "Legs", 150, "Drive through heels and squeeze at the top.");
    static readonly Exercise Wrist = E("Self-resisted wrist curls", "Forearms", 120, "Palm up, resist with the other hand. Switch at the ding.");
    static readonly Exercise RevWrist = E("Self-resisted reverse wrist curls", "Forearms", 120, "Palm down, resist with the other hand. Switch at the ding.");
    static readonly Exercise Hammer = E("Self-resisted hammer curls", "Arms", 120, "Thumb up, resist with the other hand. Switch at the ding.");
    static readonly Exercise Grip = E("Grip holds", "Forearms", 90, "Clench your fists firmly and keep breathing.");
    static readonly Exercise Biceps = E("Self-resisted biceps curls", "Arms", 150, "Palm up, resist with the other hand. Switch at the ding.");
    static readonly Exercise Diamond = E("Diamond push-ups", "Chest and arms", 120, "Hands close under chest. Use knees if needed.");
    static readonly Exercise Close = E("Close-grip push-ups", "Chest and arms", 120, "Elbows near ribs. Use knees if needed.");
    static readonly Exercise Crunch = E("Reverse crunches", "Abs", 120, "Curl hips off the floor without swinging.");
    static readonly Exercise Legs = E("Leg raises", "Abs", 120, "Keep lower back down. Bend knees if needed.");
    static readonly Exercise Plank = E("Plank", "Abs", 90, "Straight line from head to heels. Breathe.");
    static readonly Exercise Push = E("Regular push-ups", "Chest", 150, "Body straight, lower with control.");

    // Edit the weekly schedule here.
    public static readonly Dictionary<DayOfWeek, Exercise[]> Week = new()
    {
        [DayOfWeek.Monday] = new[] { Squat, Lunge, StandCalf, Crunch, Plank },
        [DayOfWeek.Tuesday] = new[] { Push, Diamond, Biceps, Hammer, Grip },
        [DayOfWeek.Wednesday] = new[] { OneCalf, Wrist, RevWrist, Grip, Legs },
        [DayOfWeek.Friday] = new[] { StandCalf, OneCalf, Lunge, Wrist, Crunch, Plank },
        [DayOfWeek.Saturday] = new[] { Split, Bridge, Close, Push, Biceps, Plank }
    };

    public static string Focus(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "LEGS · CALVES · CORE",
        DayOfWeek.Tuesday => "CHEST · ARMS · GRIP",
        DayOfWeek.Wednesday => "CALVES · FOREARMS · ABS",
        DayOfWeek.Friday => "LEGS · FOREARMS · CORE",
        _ => "LEGS · CHEST · ARMS"
    };

    public static List<Exercise> Build(DayOfWeek d)
    {
        var list = new List<Exercise> { E("Warm-up", "Warm-up", 150, "March in place, circle hips and ankles, easy half squats.") };
        foreach (var x in Week[d])
        {
            if (list.Count > 1) list.Add(E("Changeover", "Rest", 15, "Get ready."));
            list.Add(x);
        }
        list.Add(E("Changeover", "Rest", 15, "Get ready."));
        list.Add(E("Cooldown", "Cooldown", 120, "Slow breathing. Stretch legs, chest and forearms."));
        return list;
    }
}

static class Sound
{
    static SoundPlayer player;
    // Plays a bundled WAV at the chosen volume, or the generated notes if it is missing or unreadable.
    public static void Cue(Data d, string name, params (double f, double to, double s)[] notes)
    {
        if (d.Mute) return;
        try
        {
            using var src = typeof(Sound).Assembly.GetManifestResourceStream(name + ".wav");
            if (src != null)
            {
                var r = new BinaryReader(src);
                r.ReadBytes(12);
                int format = 0, channels = 0, rate = 0, bits = 0;
                while (src.Position + 8 <= src.Length)
                {
                    var id = new string(r.ReadChars(4));
                    int size = r.ReadInt32();
                    if (id == "data")
                    {
                        var raw = r.ReadBytes(size);
                        int step = bits / 8;
                        if (format == 3 && bits != 32 || step < 2 || step > 4) break;
                        var pcm = new MemoryStream();
                        var w = new BinaryWriter(pcm);
                        int length = raw.Length / step * 2;
                        w.Write("RIFF"u8); w.Write(36 + length); w.Write("WAVEfmt "u8);
                        w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2);
                        w.Write((short)(channels * 2)); w.Write((short)16); w.Write("data"u8); w.Write(length);
                        for (int i = 0; i + step <= raw.Length; i += step)
                        {
                            double v = format == 3 ? Math.Clamp(BitConverter.ToSingle(raw, i), -1f, 1f) * 32767 : BitConverter.ToInt16(raw, i + step - 2);
                            w.Write((short)(v * d.Volume));
                        }
                        pcm.Position = 0;
                        player?.Stop();
                        player = new SoundPlayer(pcm);
                        player.Play();
                        return;
                    }
                    var chunk = r.ReadBytes(size + (size & 1));
                    if (id == "fmt ")
                    {
                        format = BitConverter.ToUInt16(chunk, 0);
                        channels = BitConverter.ToUInt16(chunk, 2);
                        rate = BitConverter.ToInt32(chunk, 4);
                        bits = BitConverter.ToUInt16(chunk, 14);
                        if (format == 0xFFFE) format = BitConverter.ToUInt16(chunk, 24);
                    }
                }
            }
        }
        catch { }
        Play(d, notes);
    }

    // Each note: start frequency, end frequency, seconds.
    public static void Play(Data d, params (double f, double to, double s)[] notes)
    {
        if (d.Mute) return;
        const int rate = 22050;
        var pcm = new List<short>();
        foreach (var (f, to, s) in notes)
        {
            int n = (int)(rate * s);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double p = (double)i / n;
                phase += 2 * Math.PI * (f + (to - f) * p) / rate;
                double env = Math.Min(1, i / 200.0) * Math.Pow(1 - p, 2);
                pcm.Add((short)(Math.Sin(phase) * env * d.Volume * 20000));
            }
        }
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + pcm.Count * 2); w.Write("WAVEfmt "u8);
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2);
        w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(pcm.Count * 2);
        foreach (var v in pcm) w.Write(v);
        ms.Position = 0;
        player?.Stop();
        player = new SoundPlayer(ms);
        player.Play();
    }
}

public class MainWindow : Window
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Project365");
    static readonly string FilePath = Path.Combine(Dir, "data.json");
    static readonly string[] Fields = { "WEIGHT (KG)", "WAIST (CM)", "CHEST (CM)", "ARM (CM)", "THIGH (CM)", "CALF (CM)" };

    static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);
    static readonly Brush Bg = B("#070D1A"), Panel = B("#0E1A2C"), Item = B("#142135"), Line = B("#203047"),
        Green = B("#7FE36B"), Muted = B("#8EA0BA"), Ink = B("#EEF4FF"), Blue = B("#4DA3FF"), Clear = Brushes.Transparent;

    Data data = new();
    DateTime selected = new(2027, 1, 1), month = new(2027, 1, 1), measure = new(2027, 1, 1);
    string view = "Calendar";
    readonly Grid root = new(), shell = new();
    Grid overlay;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly Stopwatch watch = new();
    List<Exercise> steps;
    int index, lastSecond;
    bool halfway, full;
    TextBlock title, kind, clock, next, left_, how, block;
    ProgressBar bar;
    WindowState oldState;

    public MainWindow()
    {
        Title = "PROJECT 365"; Width = 1280; Height = 760; Background = Bg;
        FontFamily = new FontFamily("Segoe UI"); Content = root; root.Children.Add(shell);
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        shell.ColumnDefinitions.Add(new ColumnDefinition());
        Load();
        timer.Tick += (_, _) => Tick();
        PreviewKeyDown += OnKey;
        Closing += (_, e) => { if (steps != null) e.Cancel = !Ask("Quit and discard this workout?"); };
        Render();
    }

    // ---------- data ----------
    void Load()
    {
        if (!File.Exists(FilePath)) return;
        try { data = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new(); }
        catch { File.Copy(FilePath, FilePath + $".damaged-{DateTime.Now:yyyyMMddHHmmss}"); MessageBox.Show("Data could not be read. A copy was kept in " + Dir); }
    }
    void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(data));
        File.Move(FilePath + ".tmp", FilePath, true);
    }
    bool Ask(string s) => MessageBox.Show(s, Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes;
    static DateTime DayOf(Entry h) => (h.Day == default ? h.When : h.Day).Date;
    HashSet<DateTime> Done() => data.History.Select(DayOf).Where(d => d.Year == 2027).ToHashSet();
    static bool Training(DateTime d) => Plan.Week.ContainsKey(d.DayOfWeek);
    static IEnumerable<DateTime> Year() => Enumerable.Range(0, 365).Select(i => new DateTime(2027, 1, 1).AddDays(i));

    // ---------- building blocks ----------
    static TextBlock T(string s, double size = 14, Brush c = null, bool bold = false) => new()
    { Text = s, FontSize = size, Foreground = c ?? Ink, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
    static StackPanel Col(params UIElement[] kids) { var p = new StackPanel(); foreach (var k in kids) p.Children.Add(k); return p; }
    static Grid Cols(string widths, params UIElement[] kids)
    {
        var g = new Grid(); var w = widths.Split(',');
        for (int i = 0; i < w.Length; i++)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = (GridLength)new GridLengthConverter().ConvertFromString(w[i]) });
        for (int i = 0; i < kids.Length; i++) { Grid.SetColumn(kids[i], i); g.Children.Add(kids[i]); }
        return g;
    }
    static Border Card(UIElement child, Brush bg = null, double pad = 22) => new()
    { Child = child, Background = bg ?? Panel, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(pad), Margin = new Thickness(8) };

    Button Btn(object content, Action a, Brush bg = null, Brush fg = null)
    {
        var b = new Button
        {
            Content = content, Background = bg ?? Item, Foreground = fg ?? Ink, BorderBrush = Line, FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(4), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
            Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='12' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border></ControlTemplate>")
        };
        b.Click += (_, _) => { Sound.Play(data, (900, 700, .04)); a(); };
        return b;
    }
    UIElement Setting(string name, string note, params UIElement[] controls)
    {
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var c in controls) right.Children.Add(c);
        return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 12, 0, 12), Child = Cols("*,Auto", Col(T(name, 15, null, true), T(note, 12, Muted)), right) };
    }
    Button Switch(bool on, Action a) => Btn(on ? "  ● On" : "Off ●  ", () => { a(); Save(); Render(); }, on ? B("#3FAE6A") : Item);

    // ---------- shell ----------
    void Render()
    {
        shell.Children.Clear();
        var side = Col(T("PROJECT 365", 20, null, true), T("BODYWEIGHT TRAINING", 11, Muted));
        side.Margin = new Thickness(14, 24, 14, 14);
        foreach (var (name, icon) in new[] { ("Calendar", "▦"), ("Progress", "↗"), ("Settings", "⚙") })
        {
            var b = Btn($"{icon}    {name}", () => { view = name; Render(); }, view == name ? B("#16291F") : Clear, view == name ? Ink : Muted);
            b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 0); b.Padding = new Thickness(16);
            side.Children.Add(b);
        }
        side.Children.Add(Card(Col(T("THE 365-DAY COMMITMENT", 12, null, true), T("Calves. Legs. Forearms. Arms. Abs. Chest. Consistent work, measured honestly.", 12, Muted), T("WINDOWS DESKTOP · V1.2.0", 10, Muted)), pad: 14));
        shell.Children.Add(new Border { Child = side, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0) });

        var (head, eyebrow, hero, sub) = view switch
        {
            "Progress" => ("Your Training Progress", "PROOF OF CONSISTENCY", "Your progress,\nmade visible.", "Track completed sessions and monthly measurements throughout 2027."),
            "Settings" => ("Settings & Backup", "MAKE IT WORK FOR YOU", "Simple controls.\nNo distractions.", "Adjust the session defaults and protect your training history with a local backup."),
            _ => ("2027 Training Calendar", "365 DAYS · ONE YEAR", "Build strength.\nKeep the evidence.", "Choose a day to see the movement list and launch its automatic timer.")
        };
        var page = Col(T("YOUR TRAINING SYSTEM", 12, Green, true), T(head, 22, null, true), T(eyebrow, 12, Green, true), T(hero, 38, null, true), T(sub, 15, Muted),
            view == "Progress" ? ProgressView() : view == "Settings" ? SettingsView() : CalendarView());
        page.Width = 1300; page.Margin = new Thickness(36, 24, 36, 24);
        var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Viewbox { Child = page, VerticalAlignment = VerticalAlignment.Top } };
        Grid.SetColumn(scroll, 1); shell.Children.Add(scroll);
        if (!data.ReducedMotion) scroll.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1, TimeSpan.FromMilliseconds(180)));
    }

    UIElement CalendarView()
    {
        var done = Done();
        var days = new UniformGrid { Columns = 7 };
        foreach (var d in new[] { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" }) days.Children.Add(T(d, 11, Muted, true));
        for (int i = 0; i < ((int)month.DayOfWeek + 6) % 7; i++) days.Children.Add(new Border());
        for (int i = 0; i < DateTime.DaysInMonth(month.Year, month.Month); i++)
        {
            var d = month.AddDays(i);
            var cell = Col(T($"{d.Day}{(done.Contains(d) ? "   ✓" : "")}", 15, done.Contains(d) ? Green : Ink, true),
                T("● " + (Training(d) ? d.ToString("ddd").ToUpper() : "REST"), 10, done.Contains(d) ? Green : Training(d) ? Blue : Muted));
            var b = Btn(cell, () => { selected = d; Render(); }, d == selected ? B("#0F2A33") : Item);
            if (d == selected) b.BorderBrush = Green;
            b.Height = 76; b.HorizontalContentAlignment = HorizontalAlignment.Left;
            days.Children.Add(b);
        }
        var nav = Cols("*,Auto,Auto,Auto", T("2027 Calendar", 17, null, true),
            Btn("‹", () => { if (month.Month > 1) month = month.AddMonths(-1); Render(); }),
            T(month.ToString("MMMM yyyy"), 16, null, true),
            Btn("›", () => { if (month.Month < 12) month = month.AddMonths(1); Render(); }));

        var detail = Col(T("DAILY TRAINING", 12, Green, true), T(selected.ToString("dddd, MMMM d, yyyy"), 24, null, true));
        if (!Training(selected)) detail.Children.Add(T("Recovery day. Rest is part of the plan.", 15, Muted));
        else
        {
            detail.Children.Add(T(Plan.Focus(selected.DayOfWeek), 12, Blue, true));
            foreach (var x in Plan.Week[selected.DayOfWeek])
                detail.Children.Add(Card(Cols("*,Auto", Col(T(x.Name, 13, null, true), T(x.Type, 11, Muted)), T(Time(x.Seconds), 12, null, true)), Item, 9));
            detail.Children.Add(T("Timed routine: 2:30 warm-up, automatic exercise blocks, and a 2:00 cooldown.", 12, Muted));
            var start = Btn(done.Contains(selected) ? "Start again" : "Start workout", Start, Green, Bg);
            start.HorizontalAlignment = HorizontalAlignment.Left;
            detail.Children.Add(start);
        }
        var count = T($"{done.Count} / {Year().Count(Training)} training sessions completed", 20, Green, true);
        return Col(count, Cols("4*,3*", Card(Col(nav, days, T("● Training day   ● Recovery   ✓ Completed", 12, Muted))), Card(detail)));
    }

    UIElement ProgressView()
    {
        var done = Done();
        int streak = 0;
        if (done.Count > 0)
            for (var d = done.Max(); d.Year == 2027; d = d.AddDays(-1))
            {
                if (!Training(d)) continue;
                if (!done.Contains(d)) break;
                streak++;
            }
        Border Stat(string n, string v, string note) => Card(Col(T(n, 12, Muted, true), T(v, 30, null, true), T(note, 11, Muted)));
        var stats = Cols("*,*,*",
            Stat("WORKOUTS COMPLETED", $"{data.History.Count}", $"{done.Count * 100 / Year().Count(Training)}% of the 2027 schedule"),
            Stat("TOTAL TRAINING TIME", $"{data.History.Sum(h => h.Seconds) / 60} min", "time in completed sessions"),
            Stat("CURRENT STREAK", $"{streak}", "completed training days in a row"));

        var months = Col(T("Monthly consistency", 16, null, true));
        for (int m = 1; m <= 12; m++)
        {
            int all = Year().Count(d => d.Month == m && Training(d)), got = done.Count(d => d.Month == m);
            months.Children.Add(Cols("50,*,60", T(new DateTime(2027, m, 1).ToString("MMM"), 12, Muted),
                new ProgressBar { Maximum = all, Value = got, Height = 9, Foreground = Green, Background = Item, BorderThickness = new Thickness(0) }, T($"  {got}/{all}", 12, null, true)));
        }
        var table = Col(T("Training by movement", 16, null, true), Cols("*,100,100", T("EXERCISE", 11, Muted), T("TOTAL TIME", 11, Muted), T("LAST TRAINED", 11, Muted)));
        var lengths = Plan.Week.Values.SelectMany(a => a).DistinctBy(x => x.Name).ToDictionary(x => x.Name, x => x.Seconds);
        foreach (var g in data.History.SelectMany(h => (h.Moves ?? new()).Select(n => (n, day: DayOf(h)))).GroupBy(p => p.n))
            table.Children.Add(Cols("*,100,100", T(g.Key, 12), T($"{Math.Round(g.Count() * lengths.GetValueOrDefault(g.Key) / 60.0, MidpointRounding.AwayFromZero)} min", 12), T(g.Max(p => p.day).ToString("MMM d"), 12)));

        var key = measure.ToString("yyyy-MM");
        data.Measurements.TryGetValue(key, out var saved);
        var boxes = new List<TextBox>();
        var fields = new UniformGrid { Columns = 3 };
        for (int i = 0; i < Fields.Length; i++)
        {
            var box = new TextBox { Text = saved?[i] ?? "", Background = Bg, Foreground = Ink, CaretBrush = Ink, BorderBrush = Line, Padding = new Thickness(12, 9, 12, 9) };
            boxes.Add(box);
            var f = Col(T(Fields[i], 11, Muted, true), box); f.Margin = new Thickness(5);
            fields.Children.Add(f);
        }
        var pick = Cols("Auto,160,Auto,*", Btn("‹", () => { if (measure.Month > 1) measure = measure.AddMonths(-1); Render(); }),
            T("   " + measure.ToString("MMMM yyyy"), 15), Btn("›", () => { if (measure.Month < 12) measure = measure.AddMonths(1); Render(); }));
        var buttons = Cols("*,Auto,Auto", T(data.Measurements.Count == 0 ? "No monthly measurements saved yet." : "Saved months: " + string.Join(", ", data.Measurements.Keys.OrderBy(k => k)), 12, Muted),
            Btn("Clear fields", () => boxes.ForEach(b => b.Clear())),
            Btn("Save measurements", () => { data.Measurements[key] = boxes.Select(b => b.Text.Trim()).ToArray(); Save(); Render(); }, Green, Bg));
        return Col(stats, Cols("*,*", Card(months), Card(table)), Card(Col(T("Monthly measurements", 16, null, true), pick, fields, buttons)));
    }

    UIElement SettingsView()
    {
        var volume = new Slider { Minimum = 0, Maximum = 1, Value = data.Volume, Width = 110, VerticalAlignment = VerticalAlignment.Center };
        volume.ValueChanged += (_, e) => { data.Volume = e.NewValue; Save(); };
        var prefs = Col(T("Workout preferences", 17, null, true),
            Setting("Timed routine", "Each movement advances automatically.", T("AUTOMATIC", 12, Muted)),
            Setting("Sound effects", "Countdowns, starts, transitions and completion.", volume, Btn("Test sound", () => Sound.Cue(data, "start", (523, 523, .15), (784, 784, .4))), Switch(!data.Mute, () => data.Mute = !data.Mute)),
            Setting("Reduced motion", "Use fewer interface animations.", Switch(data.ReducedMotion, () => data.ReducedMotion = !data.ReducedMotion)),
            Setting("Fullscreen", "F11, Alt+Enter or Ctrl+Shift+F.", Btn("Toggle", Toggle)));
        var backup = Col(T("Data & backup", 17, null, true),
            Setting("Export full backup", "Workouts and measurements.", Btn("Export JSON", () => Export("json", JsonSerializer.Serialize(data)))),
            Setting("Export workout log", "A CSV file you can open in Excel.", Btn("Export CSV", () => Export("csv", "Day,Finished,Workout,Minutes\n" + string.Join("\n", data.History.Select(h => $"{DayOf(h):yyyy-MM-dd},{h.When:yyyy-MM-dd HH:mm},{h.Workout},{h.Seconds / 60}"))))),
            Setting("Restore backup", "Adds a previous backup to your records.", Btn("Choose file", Restore)),
            Setting("Reset all records", "Keeps a safety copy first.", Btn("Reset", () =>
            {
                if (!Ask("Clear all workouts and measurements?")) return;
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath + $".before-reset-{DateTime.Now:yyyyMMddHHmmss}", JsonSerializer.Serialize(data));
                data.History.Clear(); data.Measurements.Clear(); Save(); Render();
            }, B("#2A1420"), B("#FF9AA8"))));
        return Col(Cols("*,*", Card(prefs), Card(backup)), Card(Col(T("Your 2027 training rules", 16, null, true),
            T("• Five training days and two recovery days each week.\n• No gym equipment required.\n• Every exercise has a fixed time.\n• Sessions stay below 30 minutes.\n• Use controlled, pain-free movement.", 12, Muted))));
    }

    void Export(string ext, string text)
    {
        var f = new SaveFileDialog { Filter = $"{ext}|*.{ext}", FileName = $"project365-{DateTime.Today:yyyy-MM-dd}.{ext}" };
        if (f.ShowDialog() == true) File.WriteAllText(f.FileName, text);
    }
    void Restore()
    {
        var f = new OpenFileDialog { Filter = "Backup|*.json" };
        if (f.ShowDialog() != true) return;
        try
        {
            var old = JsonSerializer.Deserialize<Data>(File.ReadAllText(f.FileName));
            data.History = data.History.Concat(old.History).DistinctBy(h => h.When).ToList();
            foreach (var m in old.Measurements) data.Measurements.TryAdd(m.Key, m.Value);
            Save(); Render();
        }
        catch { MessageBox.Show("That file is not a valid backup."); }
    }

    // ---------- workout ----------
    void Start()
    {
        steps = Plan.Build(selected.DayOfWeek);
        TextBlock C(double size, Brush c, bool bold = true) { var t = T("", size, c, bold); t.TextAlignment = TextAlignment.Center; return t; }
        left_ = C(13, Green); kind = C(13, Muted); title = C(36, Ink); how = C(14, Muted, false); clock = C(120, Ink); block = C(14, Green); next = C(15, Ink);
        bar = new ProgressBar { Height = 6, Maximum = steps.Sum(s => s.Seconds), Foreground = Green, Background = Item, BorderThickness = new Thickness(0), Margin = new Thickness(0, 8, 0, 12) };
        var card = Card(Col(T(selected.ToString("dddd, MMMM d, yyyy").ToUpper(), 12, Green, true), left_, bar, kind, title, how, clock, block, Card(next, Item, 12),
            C(11, Muted)), Panel, 26);
        ((TextBlock)((StackPanel)card.Child).Children[9]).Text = "Advances and saves automatically.  Space: pause  ·  Esc: end";
        card.Width = 760; card.VerticalAlignment = VerticalAlignment.Center;
        overlay = new Grid { Background = B("#E6040914") };
        overlay.Children.Add(new Viewbox { Child = card, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(16) });
        shell.Effect = new BlurEffect { Radius = 14 }; shell.IsEnabled = false;
        root.Children.Add(overlay);
        SetThreadExecutionState(0x80000003);
        index = 0; Enter(); timer.Start();
    }
    void Enter()
    {
        var s = steps[index];
        lastSecond = -1; halfway = false;
        kind.Text = s.Type.ToUpper(); title.Text = s.Name; how.Text = s.How; block.Text = "TIMED BLOCK " + Time(s.Seconds);
        next.Text = "UP NEXT\n" + (steps.Skip(index + 1).FirstOrDefault(x => x.Type != "Rest")?.Name ?? "Finish");
        watch.Restart();
        if (s.Type == "Rest") Sound.Cue(data, "finish", (660, 660, .15), (880, 880, .25));
        else Sound.Cue(data, "start", (523, 523, .12), (784, 784, .35));
        Tick();
    }
    void Tick()
    {
        var s = steps[index];
        double elapsed = watch.Elapsed.TotalSeconds;
        if (elapsed >= s.Seconds) { if (++index < steps.Count) Enter(); else Finish(); return; }
        int left = (int)Math.Ceiling(s.Seconds - elapsed);
        clock.Text = Time(left);
        double done = steps.Take(index).Sum(x => x.Seconds) + elapsed;
        bar.Value = done;
        left_.Text = "TIME LEFT " + Time((int)Math.Ceiling(bar.Maximum - done));
        if (left != lastSecond && left <= 3) Sound.Cue(data, "tick", (420, 300, .08));
        lastSecond = left;
        if (!halfway && s.Type != "Rest" && elapsed >= s.Seconds / 2.0) { halfway = true; Sound.Play(data, (1175, 1175, .3)); }
    }
    void Stop()
    {
        timer.Stop(); watch.Reset(); steps = null;
        root.Children.Remove(overlay); shell.Effect = null; shell.IsEnabled = true;
        SetThreadExecutionState(0x80000000);
    }
    void Finish()
    {
        data.History.Add(new Entry { When = DateTime.Now, Day = selected, Workout = selected.DayOfWeek + " workout", Seconds = steps.Sum(s => s.Seconds), Moves = Plan.Week[selected.DayOfWeek].Select(x => x.Name).ToList() });
        Stop(); Save(); Render();
        Sound.Cue(data, "complete", (523, 523, .15), (659, 659, .15), (784, 784, .15), (1047, 1047, .6));
        MessageBox.Show("Workout complete. Saved to your history.", Title);
    }
    static string Time(int s) => $"{s / 60:00}:{s % 60:00}";

    void Toggle()
    {
        full = !full;
        if (full) { oldState = WindowState; WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; }
        else { WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; WindowState = oldState; }
    }
    void OnKey(object sender, KeyEventArgs e)
    {
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k == Key.F11 || (e.Key == Key.System && k == Key.Enter) || (k == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))) Toggle();
        else if (steps != null && k == Key.Space) { if (timer.IsEnabled) { timer.Stop(); watch.Stop(); kind.Text = "PAUSED"; } else { watch.Start(); timer.Start(); kind.Text = steps[index].Type.ToUpper(); } }
        else if (steps != null && k == Key.Escape) { if (Ask("End without saving?")) Stop(); }
        else return;
        e.Handled = true;
    }
}

public static class Program
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());
}
