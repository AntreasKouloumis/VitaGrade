using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace VitaGrade;

/// <summary>One app of the list: where it is, whether it runs, and what its own tab would show.</summary>
record App(string Name, string Exe, bool Running, string Badge, Color Color, IntPtr Window)
{
    /// <summary>Its page can stand inside the hub's window. Versions from before that open a window of their own.</summary>
    public bool Holds => Window != 0;
}

static class Apps
{
    public static readonly string[] Names = ["HabitHell", "TaskTuxedo", "GammaGains", "EyeballEats", "DuckyDraft", "SumSaver", "WiseSnack", "BunkerBugle"];

    /// <summary>The app's data folder, beside the hub's own.</summary>
    public static string Folder(string name) => Path.Combine(Path.GetDirectoryName(Program.Folder) ?? "", name);

    static string Show(string name) => $@"Local\{name}.show." + Program.Id(Folder(name));

    /// <summary>The apps on this PC, in the order of the names.</summary>
    public static App[] Find() => Names.Select(Find).OfType<App>().ToArray();

    static App? Find(string name)
    {
        string exe = "", badge = "";
        long window = 0;
        var color = Color.Gray;
        try
        {
            // Every app leaves this note once it has run
            var note = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder(name), "hub.json"))).RootElement;
            (exe, badge, color) = (note.GetProperty("exe").GetString() ?? "", note.GetProperty("badge").GetString() ?? "", Color.FromArgb(note.GetProperty("color").GetInt32()));
            if (note.TryGetProperty("window", out var at)) window = at.GetInt64();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or KeyNotFoundException or InvalidOperationException or FormatException) { }
        if (!File.Exists(exe)) exe = Guess(name);
        if (exe == "") return null;
        bool running = EventWaitHandle.TryOpenExisting(Show(name), out var show);
        show?.Dispose();
        // The note of a closed app is from another hour or day
        return new App(name, exe, running, running ? badge : "", color, (IntPtr)window);
    }

    /// <summary>An app that has not run since it knows the hub: from its start with Windows, or from the folder beside the hub's.</summary>
    static string Guess(string name)
    {
        if (Program.Testing) return "";
        string start = Startup.Command(name)?.Split('"').ElementAtOrDefault(1) ?? "";
        if (File.Exists(start)) return start;
        string beside = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", name, name + ".exe"));
        return File.Exists(beside) ? beside : "";
    }

    /// <summary>Starts a closed app, which then asks the hub to hold it. One that cannot do that unfolds where it always did.</summary>
    public static void Open(App app)
    {
        AllowSetForegroundWindow(-1); // otherwise Windows leaves the keyboard here
        if (EventWaitHandle.TryOpenExisting(Show(app.Name), out var show)) { using (show) show.Set(); return; }
        try
        {
            var start = new ProcessStartInfo(app.Exe) { WorkingDirectory = Path.GetDirectoryName(app.Exe) };
            if (Program.Testing) { start.ArgumentList.Add("--data"); start.ArgumentList.Add(Folder(app.Name)); }
            Process.Start(start)?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception e) { MessageBox.Show($"{app.Name} did not start.\n\n{e.Message}", "VitaGrade"); }
    }

    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
}
