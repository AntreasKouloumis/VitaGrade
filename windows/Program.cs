using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace VitaGrade;

static class Program
{
    static readonly string Usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VitaGrade");

    /// <summary>Where the settings live. "--data folder" moves it, for tests, and the apps are then looked for beside it.</summary>
    public static string Folder = Usual;
    public static bool Testing => Folder != Usual;

    /// <summary>Tells the copies apart that run on different folders. The apps make theirs the same way.</summary>
    public static string Id(string folder) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToLowerInvariant())))[..16];

    [STAThread]
    static void Main(string[] args)
    {
        int at = Array.IndexOf(args, "--data");
        if (at >= 0 && at + 1 < args.Length) Folder = Path.GetFullPath(args[at + 1]);
        string id = Id(Folder);

        // A second start opens the list of the first one, and "--quit" closes it so a build can replace the exe
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VitaGrade.show." + id);
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VitaGrade.quit." + id);
        using var one = new Mutex(true, @"Local\VitaGrade." + id, out bool first);
        if (args.Contains("--quit"))
        {
            if (first) return;
            quit.Set();
            try { one.WaitOne(8000); } catch (AbandonedMutexException) { }
            return;
        }
        if (!first) { show.Set(); return; }

        // As long as this sign exists, the apps keep their own tabs away
        using var here = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\VitaGrade.here." + id);
        Directory.CreateDirectory(Folder);
        ApplicationConfiguration.Initialize();
        using var shell = new Shell(quiet: args.Contains("--quiet"));
        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        // An app that is opened by itself comes into the hub's window
        var opens = Apps.Names.Select(name => (name, call: new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\VitaGrade.open.{name}." + id))).ToArray();
        foreach (var (name, call) in opens) ThreadPool.RegisterWaitForSingleObject(call, (_, _) => ui.Post(_ => shell.Hold(name), null), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui.Post(_ => shell.Open(), null), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => ui.Post(_ => shell.Quit(), null), null, -1, true);
        Application.Run(shell);
        foreach (var (_, call) in opens) call.Dispose();
        one.ReleaseMutex();
    }
}

/// <summary>Where the tab stands on this PC, with the same settings as the tabs of the apps.</summary>
record Settings
{
    public string Corner { get; set; } = "BottomRight";
    public int PadX { get; set; } = 12;
    public int PadY { get; set; } = 12;
    public int FreeLeft { get; set; }
    public int FreeBottom { get; set; }
    public string? Screen { get; set; }

    public static readonly Dictionary<string, string> Corners = new()
    {
        ["BottomLeft"] = "Bottom left corner", ["BottomRight"] = "Bottom right corner", ["TopLeft"] = "Top left corner", ["TopRight"] = "Top right corner", ["Free"] = "Free",
    };

    static string File_ => Path.Combine(Program.Folder, "settings.json");

    static Settings? Read(string file)
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>The first start takes the place of the app tab closest to its corner, because that tab makes room for the hub.</summary>
    public static Settings Load() => Read(File_)
        ?? Apps.Names.Select(name => Read(Path.Combine(Apps.Folder(name), "settings.json"))).Where(s => s != null && Corners.ContainsKey(s.Corner) && s.Corner != "Free").MinBy(s => s!.PadY)
        ?? new();

    public void Save()
    {
        try
        {
            File.WriteAllText(File_ + ".new", JsonSerializer.Serialize(this));
            File.Move(File_ + ".new", File_, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

static class Startup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string? Command(string name) { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue(name) as string; }

    public static bool On
    {
        get => Command("VitaGrade") != null;
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (value) k.SetValue("VitaGrade", $"\"{Environment.ProcessPath}\" --quiet"); else k.DeleteValue("VitaGrade", false);
        }
    }
}

/// <summary>Holds the tray icon and the folding window together.</summary>
class Shell : ApplicationContext
{
    public Settings Settings = Settings.Load();
    readonly NotifyIcon tray;
    readonly Panel panel;
    Pane? pane;

    public Shell(bool quiet)
    {
        panel = new Panel(this);
        tray = new NotifyIcon { Icon = AppIcon(), Text = "VitaGrade", Visible = true, ContextMenuStrip = Menu() };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        panel.Show();
        if (!quiet) Open();
    }

    public static Icon AppIcon() => new(typeof(Shell).Assembly.GetManifestResourceStream("app.ico")!);

    public ContextMenuStrip Menu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open VitaGrade", null, (_, _) => Open());
        var place = new ToolStripMenuItem("Position");
        foreach (var (key, name) in Settings.Corners) place.DropDownItems.Add(name, null, (_, _) => { panel.MoveTo(key, Settings.PadX, Settings.PadY); Moved(true); }).Tag = key;
        menu.Items.Add(place);
        var start = new ToolStripMenuItem("Start with Windows", null, (_, _) => Startup.On = !Startup.On);
        menu.Items.Add(start);
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add("Quit", null, (_, _) => Quit());
        menu.Opening += (_, _) =>
        {
            start.Checked = Startup.On;
            foreach (ToolStripMenuItem item in place.DropDownItems) item.Checked = (string?)item.Tag == Settings.Corner;
        };
        return menu;
    }

    public void Open() => panel.Unfold();

    public void ShowSettings()
    {
        if (pane == null)
        {
            pane = new Pane(this, panel);
            pane.FormClosed += (_, _) => pane = null;
            pane.Open();
        }
        else pane.Activate();
    }

    /// <summary>The hub moved, so an open settings window shows its new place. Moved by hand it stays there, also without Save.</summary>
    public void Moved(bool byHand) => pane?.Fill(byHand);

    /// <summary>The screens changed, so an open settings window comes back onto one.</summary>
    public void Stay() => pane?.Lay();

    public void Hold(string name) => panel.Hold(name);

    public void Toggle() { if (panel.Unfolded) panel.Fold(); else panel.Unfold(); }

    public void Quit()
    {
        pane?.Close();
        tray.Visible = false;
        panel.Dispose();
        ExitThread();
    }
}
