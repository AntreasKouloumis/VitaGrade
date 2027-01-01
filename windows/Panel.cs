using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace VitaGrade;

/// <summary>
/// One window that folds like the tabs of the apps: a small tab in a corner of the screen, and unfolded the list of the apps
/// on this PC. A click on one opens its page in this same window, with all apps in a row above it to switch.
/// The page is the app's own window, placed over the free part of this one, because every app runs by itself.
/// </summary>
class Panel : Form
{
    // Folded size shared with LaunchWick and the apps
    const int Wide = 200, HeadHeight = 32, RowHeight = 36, Rim = 4;
    // With a page: the size of the page as in the app's own window, and the row of apps above it
    const int PageWidth = 410, PageHeight = 860, StripHeight = 44;
    static readonly Color Paper = Color.FromArgb(28, 14, 17), Room = Color.FromArgb(18, 8, 11), Line = Color.FromArgb(82, 40, 46), Bone = Color.FromArgb(255, 241, 239),
        Ash = Color.FromArgb(191, 163, 166), CloseHover = Color.FromArgb(196, 43, 28);
    public static readonly string IconFont = Has("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets",
        TextFont = Has("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
    readonly Shell shell;
    readonly ToolTip tips = new();
    readonly System.Windows.Forms.Timer clock = new() { Interval = 1000 };
    readonly Dictionary<string, Image> marks = [];
    static readonly int Held = RegisterWindowMessage("VitaGrade.hold"); // the apps know it as Hub.Hold
    App[] apps = [];
    string shown = ""; // the app whose page is open here
    IntPtr page; // its window, once it stands in this one
    string tip = "";
    bool open, dragged, quietly = true;
    int hover = -1, pressed = -1; // from 0 on an app of the list, or one of these
    const int None = -1, FoldButton = -2, CloseButton = -3, GearButton = -4;

    public Panel(Shell shell)
    {
        this.shell = shell;
        Text = "VitaGrade";
        Icon = Shell.AppIcon();
        BackColor = Paper;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; // it stays on all day, so its place is beside the clock
        MinimizeBox = false; // nothing on the taskbar could bring it back
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        TopMost = true;
        ContextMenuStrip = new TabMenu(shell, this);
        // The badges change while the list is open. Folded there is nothing to look up.
        clock.Tick += (_, _) => Look();
        SystemEvents.DisplaySettingsChanged += ScreensChanged;
        SystemEvents.UserPreferenceChanged += TaskbarChanged;
        Tip();
    }

    public MenuColors MenuColors => new(Paper, Line, Bone, Ash, Bone);

    static bool Has(string font) { using var all = new InstalledFontCollection(); return all.Families.Any(f => f.Name == font); }

    // ---------- the list ----------

    void Look()
    {
        var next = Apps.Find();
        if (next.SequenceEqual(apps)) return;
        bool other = next.Length != apps.Length;
        apps = next;
        // The app was closed, so the list comes back
        if (page != 0 && !apps.Any(a => a.Name == shown && a.Running)) { (shown, page) = ("", 0); other = true; }
        if (other) Place(); else Invalidate();
    }

    Image Mark(App app)
    {
        string key = $"{app.Exe} {DeviceDpi}";
        if (marks.TryGetValue(key, out var mark)) return mark;
        using var icon = Icon.ExtractIcon(app.Exe, 0, S(20)) ?? Shell.AppIcon();
        return marks[key] = icon.ToBitmap();
    }

    // ---------- the header and the rows ----------

    int S(float v) => (int)MathF.Round(v * DeviceDpi / 96);
    Rectangle CloseSpot => new(ClientSize.Width - S(33), S(3), S(30), S(26));
    Rectangle FoldSpot => new(ClientSize.Width - S(57), S(3), S(24), S(26));
    Rectangle GearSpot => new(ClientSize.Width - S(81), S(3), S(24), S(26));
    bool Paged => shown != "";
    int Above => S(HeadHeight + StripHeight);
    /// <summary>A row of the list, or with a page its place in the row above it.</summary>
    Rectangle Row(int i) => Paged ? Rectangle.FromLTRB(S(Rim) + i * (ClientSize.Width - 2 * S(Rim)) / apps.Length, S(HeadHeight + Rim), S(Rim) + (i + 1) * (ClientSize.Width - 2 * S(Rim)) / apps.Length, S(HeadHeight + StripHeight - Rim)) : new(S(Rim), S(HeadHeight + Rim) + i * S(RowHeight), ClientSize.Width - 2 * S(Rim), S(RowHeight));

    void Tip()
    {
        string next = hover == FoldButton ? open ? "Fold" : "Unfold" : hover == CloseButton ? "Close VitaGrade" : hover == GearButton ? "Settings" : hover >= 0 && hover < apps.Length ? Paged ? apps[hover].Badge == "" ? apps[hover].Name : $"{apps[hover].Name}: {apps[hover].Badge}" : apps[hover].Running ? "" : $"Start {apps[hover].Name}" : open ? "" : "VitaGrade";
        if (next != tip) tips.SetToolTip(this, tip = next);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var bold = new Font(TextFont, 9.5f * DeviceDpi / 72, GraphicsUnit.Pixel);
        using var small = new Font(TextFont, S(11), GraphicsUnit.Pixel);
        const TextFormatFlags middle = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        g.DrawImage(heart, S(16), S(6), S(20), S(20));
        TextRenderer.DrawText(g, "VitaGrade", bold, new Rectangle(S(42), S(1), (open ? GearSpot : FoldSpot).Left - S(42), S(HeadHeight)), Bone, middle);
        if (open) Button(g, GearSpot, "\uE713", hover == GearButton ? Line : null);
        Button(g, FoldSpot, open ? "\uE70D" : "\uE70E", hover == FoldButton ? Line : null);
        Button(g, CloseSpot, "\uE8BB", hover == CloseButton ? CloseHover : null);
        if (!open) return;
        using (var edge = new SolidBrush(Line)) g.FillRectangle(edge, 0, S(HeadHeight) - 1, ClientSize.Width, 1);
        if (apps.Length == 0) TextRenderer.DrawText(g, "No apps on this PC yet", small, Row(0), Ash, middle | TextFormatFlags.HorizontalCenter);
        if (Paged && page == 0) TextRenderer.DrawText(g, $"Starting {shown}", bold, new Rectangle(0, Above, ClientSize.Width, ClientSize.Height - Above), Ash, middle | TextFormatFlags.HorizontalCenter);
        for (int i = 0; i < apps.Length; i++)
        {
            var (app, row) = (apps[i], Row(i));
            if (Paged)
            {
                if (hover == i || app.Name == shown) { using var glow = new SolidBrush(Line); using var shape = Round(row, S(6)); g.FillPath(glow, shape); }
                int size = S(22), x = row.Left + (row.Width - size) / 2, y = row.Top + (row.Height - size) / 2;
                g.DrawImage(Mark(app), x, y, size, size);
                if (app.Badge != "") { using var dot = new SolidBrush(app.Color); g.FillEllipse(dot, x + size - S(4), y - S(3), S(8), S(8)); }
                continue;
            }
            if (hover == i) { using var glow = new SolidBrush(Line); using var shape = Round(row, S(6)); g.FillPath(glow, shape); }
            g.DrawImage(Mark(app), S(16), row.Top + (row.Height - S(20)) / 2, S(20), S(20));
            int end = row.Right - S(8);
            if (app.Badge != "")
            {
                int high = S(16), pill = Math.Max(high, TextRenderer.MeasureText(g, app.Badge, small, Size.Empty, middle).Width + S(8));
                var spot = new Rectangle(end - pill, row.Top + (row.Height - high) / 2, pill, high);
                using var back = new SolidBrush(app.Color);
                using var shape = Round(spot, high / 2);
                g.FillPath(back, shape);
                TextRenderer.DrawText(g, app.Badge, small, spot, Room, middle | TextFormatFlags.HorizontalCenter);
                end = spot.Left - S(6);
            }
            TextRenderer.DrawText(g, app.Name, bold, new Rectangle(S(42), row.Top, end - S(42), row.Height), app.Running ? Bone : Ash, middle | TextFormatFlags.EndEllipsis);
        }
    }

    readonly Image heart = new Icon(Shell.AppIcon(), 64, 64).ToBitmap();

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    void Button(Graphics g, Rectangle spot, string glyph, Color? back)
    {
        using var font = new Font(IconFont, 9f * DeviceDpi / 72, GraphicsUnit.Pixel);
        if (back is { } color) { using var fill = new SolidBrush(color); g.FillRectangle(fill, spot); }
        TextRenderer.DrawText(g, glyph, font, spot, back == null ? Ash : Bone, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    int Under(Point p)
    {
        if (FoldSpot.Contains(p)) return FoldButton;
        if (CloseSpot.Contains(p)) return CloseButton;
        if (open && GearSpot.Contains(p)) return GearButton;
        if (open) for (int i = 0; i < apps.Length; i++) if (Row(i).Contains(p)) return i;
        return None;
    }

    void Hover(int now)
    {
        if (now == hover) return;
        hover = now;
        Tip();
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Hover(Under(e.Location));
        // Beside the buttons the header moves the window, as in LaunchWick
        Cursor = hover != None ? Cursors.Hand : e.Y < S(HeadHeight) ? Cursors.SizeAll : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(None); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        pressed = Under(e.Location);
        if (pressed != None || e.Y >= S(HeadHeight)) return;
        var before = Location;
        ReleaseCapture();
        dragged = true;
        SendMessage(Handle, 0xA1, 2, 0); // Windows moves it, and returns once it is dropped
        dragged = false;
        // A press that did not move it is a click
        if (Location == before) { if (!open) Unfold(); return; }
        Dropped(before);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        int on = pressed == Under(e.Location) ? pressed : None;
        pressed = None;
        if (on == FoldButton) shell.Toggle();
        else if (on == GearButton) shell.ShowSettings();
        else if (on == CloseButton) BeginInvoke(shell.Quit);
        else if (on >= 0 && on < apps.Length) Pick(apps[on]);
    }

    void Pick(App app)
    {
        if (app.Name == shown && page != 0) return;
        if (app.Running && app.Holds) { Hold(app.Name); return; }
        // It asks to be held as soon as it runs
        if (app.Holds) { LetGo(); shown = app.Name; Place(); } else Fold();
        Apps.Open(app);
    }

    // ---------- the page of an app ----------

    /// <summary>Shows the page of a running app in this window. The one that was here goes back to rest.</summary>
    public void Hold(string name)
    {
        var app = Apps.Find().FirstOrDefault(a => a.Name == name);
        if (app is not { Running: true, Holds: true }) return;
        if (!open) Unfold();
        if (page != app.Window) LetGo();
        (shown, page) = (name, app.Window);
        AllowSetForegroundWindow(-1); // otherwise Windows leaves the keyboard here
        Place();
    }

    void LetGo()
    {
        if (page != 0) PostMessage(page, Held, Handle, 0);
        (shown, page) = ("", 0);
    }

    /// <summary>The page follows this window. It finds the place by itself from here.</summary>
    void Carry() { if (page != 0 && open) PostMessage(page, Held, Handle, Above); }

    /// <summary>A word from the app: its page was clicked, or it folded by itself.</summary>
    void Heard(IntPtr from, int what)
    {
        if (from != page) return;
        if (what != 0) SetWindowPos(Handle, page, 0, 0, 0, 0, 0x13);
        else { page = 0; Fold(); }
    }

    // ---------- folding ----------

    public bool Unfolded => open;

    public void Unfold()
    {
        quietly = false;
        open = true;
        apps = Apps.Find();
        clock.Start();
        Place();
        Show();
        // On top of an app that is unfolded over it
        TopMost = false;
        TopMost = true;
        Activate();
    }

    public void Fold()
    {
        LetGo();
        open = false;
        clock.Stop();
        Hover(None);
        Place();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys key)
    {
        if (key == Keys.Escape && open) { Fold(); return true; }
        return base.ProcessCmdKey(ref m, key);
    }

    protected override bool ShowWithoutActivation => quietly;

    // ---------- its place, with the same settings as the apps ----------

    Rectangle Area => (Screen.AllScreens.FirstOrDefault(s => s.DeviceName == shell.Settings.Screen) ?? Screen.PrimaryScreen!).WorkingArea;

    /// <summary>In its corner with its padding. Free, it keeps its bottom edge where it was dropped.</summary>
    void Place()
    {
        var s = shell.Settings;
        var area = Area;
        if (IsHandleCreated && !area.Contains(Location)) Location = area.Location; // on the right screen first, because each one has its own scale
        var size = open && Paged ? new Size(S(PageWidth + 2 * Rim), Math.Min(Above + S(PageHeight + Rim), area.Height - S(24))) : new Size(S(Wide), S(HeadHeight) + (open ? 2 * S(Rim) + Math.Max(1, apps.Length) * S(RowHeight) : 0));
        Bounds = Spot(s, area, size, DeviceDpi);
        Carry();
        Invalidate();
    }

    /// <summary>Always whole on the screen, also when the place was saved on a larger one or one that is gone.</summary>
    public static Rectangle Spot(Settings s, Rectangle area, Size size, int dpi)
    {
        int px = (int)MathF.Round(s.PadX * dpi / 96f), py = (int)MathF.Round(s.PadY * dpi / 96f), x, y;
        if (s.Corner == "Free") { x = s.FreeLeft; y = s.FreeBottom - size.Height; }
        else
        {
            x = s.Corner.EndsWith("Left") ? area.Left + px : area.Right - size.Width - px;
            y = s.Corner.StartsWith("Top") ? area.Top + py : area.Bottom - size.Height - py;
        }
        x = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - size.Width));
        y = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
        return new Rectangle(x, y, size.Width, size.Height);
    }

    /// <summary>
    /// Dropped somewhere, it stays there as Free. The padding keeps its numbers, so picking a corner again brings back the old place.
    /// An unfolded page that the screen edge pushed away from the tab's height leaves that height alone on a move to the side.
    /// </summary>
    void Dropped(Point before)
    {
        var s = shell.Settings;
        var screen = Screen.FromRectangle(Bounds);
        int tab = s.Corner == "Free" ? s.FreeBottom : s.Corner.StartsWith("Top") ? Area.Top + S(s.PadY) + S(HeadHeight) : Area.Bottom - S(s.PadY);
        bool aside = open && before.Y + Height != tab && Math.Abs(Top - before.Y) <= S(24) && screen.DeviceName == Screen.FromPoint(before).DeviceName;
        s.FreeBottom = aside ? tab : Bottom;
        (s.Screen, s.Corner, s.FreeLeft) = (screen.DeviceName, "Free", Left);
        s.Save();
        Place();
        shell.Moved(true);
    }

    public void MoveTo(string corner, int padX, int padY)
    {
        var s = shell.Settings;
        if (corner == "Free" && s.Corner != "Free") { s.FreeLeft = Left; s.FreeBottom = Bottom; }
        (s.Corner, s.PadX, s.PadY) = (corner, padX, padY);
        s.Save();
        Place();
        shell.Moved(false);
    }

    public void ShowSettings() => shell.ShowSettings();

    /// <summary>An open settings window shows what the menu just changed.</summary>
    public void Tell() => shell.Started();

    /// <summary>The place from before the settings were opened, when they are closed without saving.</summary>
    public void PutBack(Settings was)
    {
        if (shell.Settings == was) return;
        (shell.Settings = was).Save();
        Place();
    }

    // ---------- the window ----------

    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x80; return p; } // not in Alt+Tab
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) Place(); }
    protected override void OnMove(EventArgs e) { base.OnMove(e); Carry(); }
    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); BeginInvoke(Settle); }

    // Windows tells these two after it has measured the screens again
    void ScreensChanged(object? sender, EventArgs e) { if (IsHandleCreated) BeginInvoke(Settle); }
    void TaskbarChanged(object? sender, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.Desktop && IsHandleCreated) BeginInvoke(Settle); }

    /// <summary>Back to its place after a change of the screens. While the mouse holds it, the drop does that.</summary>
    void Settle() { if (!dragged && Visible) { Place(); shell.Stay(); } }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Fold(); }
        // Another program asked it to end
        else if (e.CloseReason == CloseReason.TaskManagerClosing) { e.Cancel = true; BeginInvoke(shell.Quit); }
        base.OnFormClosing(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2, dark = 1;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Held) { Heard(m.WParam, (int)m.LParam); return; }
        // Always right below the page, or a click up here would cover it
        // (WM_WINDOWPOSCHANGING: the second handle is the window to stand below, and flag 4 leaves the order alone)
        if (m.Msg == 0x46 && page != 0 && (Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size + 16) & 4) == 0) Marshal.WriteIntPtr(m.LParam, IntPtr.Size, page);
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { SystemEvents.DisplaySettingsChanged -= ScreensChanged; SystemEvents.UserPreferenceChanged -= TaskbarChanged; if (IsHandleCreated) LetGo(); clock.Dispose(); tips.Dispose(); }
        base.Dispose(disposing);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, int w, int l);
}
