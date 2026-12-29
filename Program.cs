using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Project365;

public record Exercise(string Name, string Type, int Seconds, string How);
public record Entry(DateTime When, string Workout, int Seconds);
public class Data
{
    public List<Entry> History { get; set; } = new();
    public double Volume { get; set; } = 0.6;
    public bool Mute { get; set; }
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
        [DayOfWeek.Friday] = new[] { Split, Bridge, StandCalf, Legs, Crunch },
        [DayOfWeek.Saturday] = new[] { Close, Push, Biceps, Hammer, Plank }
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
    static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(255, 138, 61));

    Data data = new();
    readonly Grid page = new() { Width = 900, Height = 640 };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly Stopwatch watch = new();
    List<Exercise> steps;
    int index, lastSecond;
    bool halfway, full;
    string workout;
    TextBlock title, kind, how, clock, next, total;
    ProgressBar bar;
    WindowState oldState;

    public MainWindow()
    {
        Title = "PROJECT 365";
        Width = 1000; Height = 720;
        Background = new SolidColorBrush(Color.FromRgb(16, 18, 24));
        Content = new Viewbox { Child = page, Margin = new Thickness(12) };
        Load();
        timer.Tick += (_, _) => Tick();
        PreviewKeyDown += Keys_;
        Closing += (_, e) =>
        {
            if (timer.IsEnabled || (steps != null && index < steps.Count))
                e.Cancel = MessageBox.Show("Quit and discard this workout?", Title, MessageBoxButton.YesNo) == MessageBoxResult.No;
        };
        Home();
    }

    void Load()
    {
        if (!File.Exists(FilePath)) return;
        try { data = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new(); }
        catch
        {
            File.Copy(FilePath, FilePath + $".damaged-{DateTime.Now:yyyyMMddHHmmss}");
            MessageBox.Show("Your data file could not be read. A copy was kept in " + Dir);
        }
    }

    void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(data));
        File.Move(FilePath + ".tmp", FilePath, true);
    }

    static TextBlock Text(string s, double size, Brush color = null) => new()
    {
        Text = s, FontSize = size, Foreground = color ?? Brushes.White, TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center, Margin = new Thickness(6)
    };

    Button Btn(string s, Action a)
    {
        var b = new Button { Content = s, FontSize = 18, Padding = new Thickness(22, 8, 22, 8), Margin = new Thickness(6) };
        b.Click += (_, _) => { Sound.Play(data, (900, 700, .04)); a(); };
        return b;
    }

    static StackPanel Row(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    void Show(params UIElement[] items)
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in items) p.Children.Add(i);
        page.Children.Clear();
        page.Children.Add(p);
    }

    void Home()
    {
        steps = null;
        var today = DateTime.Today;
        var days = new ComboBox { FontSize = 16, Width = 180, Margin = new Thickness(6) };
        foreach (var d in Plan.Week.Keys) days.Items.Add(d);
        bool rest = !Plan.Week.ContainsKey(today.DayOfWeek);
        days.SelectedItem = rest ? DayOfWeek.Monday : today.DayOfWeek;

        var month = new UniformGrid { Columns = 7, Width = 420 };
        for (int i = 1; i <= DateTime.DaysInMonth(today.Year, today.Month); i++)
        {
            var date = new DateTime(today.Year, today.Month, i);
            bool done = data.History.Any(h => h.When.Date == date);
            month.Children.Add(Text(done ? $"{i} ✓" : $"{i}", 15, done ? Accent : date == today ? Brushes.White : Brushes.Gray));
        }
        int monthCount = data.History.Count(h => h.When.Year == today.Year && h.When.Month == today.Month);
        var recent = string.Join("\n", data.History.OrderByDescending(h => h.When).Take(3).Select(h => $"{h.When:dd MMM HH:mm}  {h.Workout}"));

        var volume = new Slider { Minimum = 0, Maximum = 1, Value = data.Volume, Width = 140, VerticalAlignment = VerticalAlignment.Center };
        volume.ValueChanged += (_, e) => { data.Volume = e.NewValue; Save(); };
        var mute = new CheckBox { Content = "Mute", IsChecked = data.Mute, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10) };
        mute.Click += (_, _) => { data.Mute = mute.IsChecked == true; Save(); };

        Show(Text("PROJECT 365", 44, Accent),
            Text(rest ? "Today is a recovery day." : "Today's workout is ready.", 18),
            Row(days, Btn("Start Workout", () => Start((DayOfWeek)days.SelectedItem))),
            Text($"{today:MMMM yyyy}: {monthCount} workouts    All time: {data.History.Count} workouts, {data.History.Sum(h => h.Seconds) / 60} minutes", 16),
            month, Text(recent, 14, Brushes.Gray),
            Row(Text("Volume", 14), volume, mute, Btn("Back up", Backup), Btn("Restore", Restore), Btn("Fullscreen (F11)", Toggle)));
    }

    void Start(DayOfWeek d)
    {
        steps = Plan.Build(d);
        workout = d + " workout";
        kind = Text("", 20, Accent); title = Text("", 40); how = Text("", 20, Brushes.LightGray);
        clock = Text("", 130); next = Text("", 18); total = Text("", 16, Brushes.Gray);
        bar = new ProgressBar { Height = 10, Maximum = steps.Sum(s => s.Seconds), Foreground = Accent, Margin = new Thickness(40, 12, 40, 4) };
        Button pause = null;
        pause = Btn("Pause", () =>
        {
            if (timer.IsEnabled) { timer.Stop(); watch.Stop(); pause.Content = "Resume"; }
            else { timer.Start(); watch.Start(); pause.Content = "Pause"; }
        });
        Show(kind, title, how, clock, next, bar, total, Row(pause, Btn("End workout", () =>
        {
            if (MessageBox.Show("End without saving?", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            Stop(); Home();
        })));
        SetThreadExecutionState(0x80000003);
        index = 0;
        Enter();
        timer.Start();
    }

    void Enter()
    {
        var s = steps[index];
        lastSecond = -1; halfway = false;
        kind.Text = s.Type.ToUpper(); title.Text = s.Name; how.Text = s.How;
        var coming = steps.Skip(index + 1).FirstOrDefault(x => x.Type != "Rest");
        next.Text = "Next: " + (coming?.Name ?? "Finish") + $"    Allocated: {Time(s.Seconds)}";
        watch.Restart();
        if (s.Type == "Rest") Sound.Play(data, (660, 660, .15), (880, 880, .25), (300, 900, .35));
        else Sound.Play(data, (523, 523, .12), (784, 784, .35));
        Tick();
    }

    void Tick()
    {
        var s = steps[index];
        double elapsed = watch.Elapsed.TotalSeconds;
        if (elapsed >= s.Seconds)
        {
            if (++index < steps.Count) Enter(); else Finish();
            return;
        }
        int left = (int)Math.Ceiling(s.Seconds - elapsed);
        clock.Text = Time(left);
        double done = steps.Take(index).Sum(x => x.Seconds) + elapsed;
        bar.Value = done;
        total.Text = $"Session remaining: {Time((int)Math.Ceiling(bar.Maximum - done))}";
        if (left != lastSecond && left <= 3) Sound.Play(data, (420, 300, .08));
        lastSecond = left;
        if (!halfway && s.Type != "Rest" && elapsed >= s.Seconds / 2.0)
        {
            halfway = true;
            Sound.Play(data, (1175, 1175, .3));
        }
    }

    void Stop()
    {
        timer.Stop(); watch.Reset(); steps = null;
        SetThreadExecutionState(0x80000000);
    }

    void Finish()
    {
        data.History.Add(new Entry(DateTime.Now, workout, steps.Sum(s => s.Seconds)));
        Stop(); Save();
        Sound.Play(data, (523, 523, .15), (659, 659, .15), (784, 784, .15), (1047, 1047, .6));
        Show(Text("Workout complete", 44, Accent), Text("Saved to your history.", 20), Row(Btn("Done", Home)));
    }

    static string Time(int s) => $"{s / 60}:{s % 60:00}";

    void Backup()
    {
        var f = new SaveFileDialog { Filter = "Backup|*.json", FileName = $"project365-{DateTime.Today:yyyy-MM-dd}.json" };
        if (f.ShowDialog() == true) File.WriteAllText(f.FileName, JsonSerializer.Serialize(data));
    }

    void Restore()
    {
        var f = new OpenFileDialog { Filter = "Backup|*.json" };
        if (f.ShowDialog() != true) return;
        try
        {
            var old = JsonSerializer.Deserialize<Data>(File.ReadAllText(f.FileName));
            data.History = data.History.Union(old.History).ToList();
            Save(); Home();
        }
        catch { MessageBox.Show("That file is not a valid backup."); }
    }

    void Toggle()
    {
        full = !full;
        if (full)
        {
            oldState = WindowState;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = oldState;
        }
    }

    void Keys_(object sender, KeyEventArgs e)
    {
        bool alt = e.Key == Key.System && e.SystemKey == Key.Enter;
        bool ctrl = e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift);
        if (e.Key == Key.F11 || (e.Key == Key.System && e.SystemKey == Key.F11) || alt || ctrl)
        {
            Toggle();
            e.Handled = true;
        }
    }
}

public static class Program
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());
}
