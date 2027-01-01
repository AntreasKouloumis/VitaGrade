using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VitaGrade;

/// <summary>
/// The settings, in a small window of their own like the ones of the apps. The hub moves along while the position changes,
/// Save keeps that, and every other way out puts it back. A place it was dragged to stays.
/// </summary>
class Pane : Form
{
    public static readonly Color Paper = Color.FromArgb(28, 14, 17), Raised = Color.FromArgb(40, 21, 25), Field = Color.FromArgb(52, 28, 33), Line = Color.FromArgb(82, 40, 46),
        Bone = Color.FromArgb(255, 241, 239), Ash = Color.FromArgb(191, 163, 166), Heart = Color.FromArgb(200, 40, 60), CloseHover = Color.FromArgb(196, 43, 28);
    const int Wide = 420, High = 368, RowHeight = 48, Side = 24;
    static readonly Rectangle PlaceCard = new(Side, 48, Wide - 2 * Side, 3 * RowHeight + 8), StartCard = new(Side, 240, Wide - 2 * Side, RowHeight + 8);
    readonly Shell shell;
    readonly Panel panel;
    Settings was;
    readonly Image mark = new Icon(Shell.AppIcon(), 64, 64).ToBitmap();
    readonly Choice corner = new() { AccessibleName = "Position" };
    readonly Number padX = new() { AccessibleName = "Padding X" }, padY = new() { AccessibleName = "Padding Y" };
    readonly Switch startup = new() { AccessibleName = "Start with Windows" };
    readonly Push save = new(true) { Text = "Save" }, cancel = new(false) { Text = "Cancel" };
    bool filling, saved, overClose;

    public Pane(Shell shell, Panel panel)
    {
        (this.shell, this.panel, was) = (shell, panel, shell.Settings with { });
        Text = "VitaGrade settings";
        Icon = Shell.AppIcon();
        BackColor = Paper;
        ForeColor = Bone;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        TopMost = true;
        Location = panel.Location; // the same screen, and so the same scale
        corner.Items.AddRange([.. Settings.Corners.Values]);
        startup.Checked = Startup.On;
        Controls.AddRange([corner, padX, padY, startup, save, cancel]);
        Fill();
        corner.SelectedIndexChanged += (_, _) => Try();
        padX.TextChanged += (_, _) => Try();
        padY.TextChanged += (_, _) => Try();
        save.Click += (_, _) => { saved = true; if (startup.Checked != Startup.On) Startup.On = startup.Checked; Close(); };
        cancel.Click += (_, _) => Close();
        (AcceptButton, CancelButton) = (save, cancel);
    }

    /// <summary>In the middle of the hub's screen.</summary>
    public void Open()
    {
        _ = Handle;
        var area = Screen.FromControl(panel).WorkingArea;
        Location = new Point(area.Left + (area.Width - S(Wide)) / 2, area.Top + (area.Height - S(High)) / 2);
        Lay();
        Show();
        Activate();
    }

    /// <summary>What the hub says now. [keep] makes that the place to go back to.</summary>
    public void Fill(bool keep = false)
    {
        if (keep) was = shell.Settings with { };
        filling = true;
        var s = shell.Settings;
        corner.SelectedIndex = Math.Max(0, Settings.Corners.Keys.ToList().IndexOf(s.Corner));
        (padX.Value, padY.Value) = (s.PadX, s.PadY);
        padX.Visible = padY.Visible = s.Corner != "Free"; // dropped anywhere, there is no corner to measure from
        filling = false;
        Invalidate();
    }

    /// <summary>The menu changed it while this window is open.</summary>
    public void Started() => startup.Checked = Startup.On;

    void Try() { if (!filling) panel.MoveTo(Settings.Corners.Keys.ElementAt(corner.SelectedIndex), padX.Value, padY.Value); }

    // ---------- the look ----------

    int S(float v) => (int)MathF.Round(v * DeviceDpi / 96);
    Rectangle S(Rectangle r) => Rectangle.FromLTRB(S(r.Left), S(r.Top), S(r.Right), S(r.Bottom));
    static Rectangle Row(Rectangle card, int i) => new(card.Left + 16, card.Top + 4 + i * RowHeight, card.Width - 32, RowHeight);
    static Rectangle NumberBox(int i) { var row = Row(PlaceCard, i); return new(row.Right - 84, row.Top + 8, 84, 32); }
    Rectangle CloseSpot => S(new Rectangle(Wide - 44, 8, 32, 32));

    /// <summary>Puts everything in its place for the scale of this screen, and never past the edge of it.</summary>
    public void Lay()
    {
        var area = Screen.FromControl(this).WorkingArea;
        Bounds = new Rectangle(Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - S(Wide))), Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - S(High))), S(Wide), S(High));
        var old = Font;
        Font = new Font(Panel.TextFont, S(13), GraphicsUnit.Pixel);
        if (old != DefaultFont) old.Dispose();
        var row = Row(PlaceCard, 0);
        corner.ItemHeight = S(26);
        corner.Bounds = S(new Rectangle(row.Right - 210, row.Top + 8, 210, 32));
        foreach (var (box, i) in new[] { (padX, 1), (padY, 2) })
        {
            var spot = S(NumberBox(i));
            box.Bounds = new Rectangle(spot.Left + S(12), spot.Top + (spot.Height - box.PreferredHeight) / 2, spot.Width - S(20), box.PreferredHeight);
        }
        row = Row(StartCard, 0);
        startup.Bounds = S(new Rectangle(row.Right - 40, row.Top + 14, 40, 20));
        save.Bounds = S(new Rectangle(Wide - Side - 176, 312, 84, 32));
        cancel.Bounds = S(new Rectangle(Wide - Side - 84, 312, 84, 32));
        Invalidate(true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        const TextFormatFlags middle = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        g.DrawImage(mark, S(new Rectangle(Side, 12, 24, 24)));
        TextRenderer.DrawText(g, "VitaGrade settings", Font, S(new Rectangle(Side + 32, 0, 260, 48)), Bone, middle);
        if (overClose) { using var red = new SolidBrush(CloseHover); g.FillRectangle(red, CloseSpot); }
        using (var icons = new Font(Panel.IconFont, S(12), GraphicsUnit.Pixel)) TextRenderer.DrawText(g, "\uE8BB", icons, CloseSpot, overClose ? Bone : Ash, middle | TextFormatFlags.HorizontalCenter);

        bool free = shell.Settings.Corner == "Free";
        Card(g, PlaceCard, ("Position", false), ("Padding X", free), ("Padding Y", free));
        Box(g, S(NumberBox(1)), S(5), free ? Raised : Field, padX.Focused ? Ash : Line);
        Box(g, S(NumberBox(2)), S(5), free ? Raised : Field, padY.Focused ? Ash : Line);
        TextRenderer.DrawText(g, "Or drag the tab. It stays where you drop it.", Font, S(new Rectangle(Side, 200, Wide - 2 * Side, 40)), Ash, middle);
        Card(g, StartCard, ("Start with Windows", false));
    }

    void Card(Graphics g, Rectangle card, params (string Name, bool Off)[] rows)
    {
        Box(g, S(card), S(8), Raised, Line);
        for (int i = 0; i < rows.Length; i++)
        {
            var row = S(Row(card, i));
            if (i > 0) { using var edge = new SolidBrush(Line); g.FillRectangle(edge, row.Left, row.Top, row.Width, 1); }
            TextRenderer.DrawText(g, rows[i].Name, Font, row, rows[i].Off ? Color.FromArgb(120, 98, 101) : Bone, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    public static void Box(Graphics g, Rectangle spot, int radius, Color fill, Color? edge)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Panel.Round(new Rectangle(spot.Left, spot.Top, spot.Width - 1, spot.Height - 1), radius);
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, shape);
        if (edge is { } color) { using var pen = new Pen(color); g.DrawPath(pen, shape); }
    }

    // ---------- the window ----------

    void Over(bool now) { if (now == overClose) return; overClose = now; Invalidate(CloseSpot); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Over(false); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Over(CloseSpot.Contains(e.Location));
        Cursor = overClose ? Cursors.Hand : e.Y < S(48) ? Cursors.SizeAll : Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || e.Y >= S(48)) return;
        if (CloseSpot.Contains(e.Location)) { Close(); return; }
        ReleaseCapture();
        SendMessage(Handle, 0xA1, 2, 0); // Windows moves it, and returns once it is dropped
        Lay();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); BeginInvoke(Lay); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!saved) panel.PutBack(was);
        base.OnFormClosing(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }

    protected override void Dispose(bool disposing) { if (disposing) mark.Dispose(); base.Dispose(disposing); }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, int w, int l);
}

/// <summary>The ready-made list with the colours of the hub. Windows would paint its closed face light.</summary>
class Choice : ComboBox
{
    public Choice()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        (BackColor, ForeColor, Cursor) = (Pane.Field, Pane.Bone, Cursors.Hand);
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        using var back = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Pane.Line : Pane.Field);
        e.Graphics.FillRectangle(back, e.Bounds);
        Write(e.Graphics, e.Bounds, Items[e.Index]);
    }

    void Write(Graphics g, Rectangle spot, object? item) =>
        TextRenderer.DrawText(g, item?.ToString(), Font, new Rectangle(spot.Left + 12 * DeviceDpi / 96, spot.Top, spot.Width, spot.Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0xF) return; // painted
        using var g = Graphics.FromHwnd(Handle);
        using (var around = new SolidBrush(Pane.Raised)) g.FillRectangle(around, ClientRectangle);
        Pane.Box(g, ClientRectangle, 5 * DeviceDpi / 96, Pane.Field, Focused ? Pane.Ash : Pane.Line);
        Write(g, ClientRectangle, SelectedItem);
        using var icons = new Font(Panel.IconFont, 10f * DeviceDpi / 96, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, "\uE70D", icons, new Rectangle(Width - Height, 0, Height, Height), Pane.Ash, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>A whole number from 0 to 9999. The arrow keys count it up and down, with Shift by ten.</summary>
class Number : TextBox
{
    public Number() { Text = "0"; (BorderStyle, MaxLength, BackColor, ForeColor) = (BorderStyle.None, 4, Pane.Field, Pane.Bone); }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => int.TryParse(Text, out int value) ? Math.Clamp(value, 0, 9999) : 0;
        set { if (value != Value) Text = value.ToString(); }
    }

    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.Style |= 0x2000; return p; } } // digits only

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is not (Keys.Up or Keys.Down)) return;
        Value = Math.Clamp(Value + (e.KeyCode == Keys.Up ? 1 : -1) * (e.Shift ? 10 : 1), 0, 9999);
        SelectionStart = Text.Length;
        e.Handled = true;
    }

    // The box around it belongs to the window
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Parent?.Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Text = Value.ToString(); Parent?.Invalidate(); }
}

/// <summary>A check box that looks like the switches in the settings of the apps.</summary>
class Switch : CheckBox
{
    public Switch() => Cursor = Cursors.Hand;

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Pane.Raised);
        Pane.Box(e.Graphics, ClientRectangle, Height / 2 - 1, Checked ? Pane.Heart : Pane.Field, Focused ? Pane.Bone : Checked ? Pane.Heart : Pane.Line);
        int gap = Height / 5, dot = Height - 2 * gap;
        using var knob = new SolidBrush(Checked ? Color.White : Pane.Ash);
        e.Graphics.FillEllipse(knob, Checked ? Width - gap - dot - 1 : gap, gap, dot - 1, dot - 1);
    }
}

class Push : Button
{
    readonly bool main;
    bool over;

    public Push(bool main) => (this.main, Cursor) = (main, Cursors.Hand);

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Pane.Paper);
        var back = main ? over ? Color.FromArgb(222, 58, 78) : Pane.Heart : over ? Pane.Line : Pane.Field;
        Pane.Box(e.Graphics, ClientRectangle, 5 * DeviceDpi / 96, back, Focused ? Pane.Bone : main ? back : Pane.Line);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Pane.Bone, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }
}
