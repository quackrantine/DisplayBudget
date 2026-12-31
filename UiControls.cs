using System.Drawing.Drawing2D;

namespace DisplayBudget;

/// <summary>Colour table so drop-down menus match the dark theme.</summary>
internal sealed class DarkMenuColors : ProfessionalColorTable
{
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Theme.Border;
    public override Color ToolStripDropDownBackground => Theme.Input;
    public override Color ImageMarginGradientBegin => Theme.Input;
    public override Color ImageMarginGradientMiddle => Theme.Input;
    public override Color ImageMarginGradientEnd => Theme.Input;
    public override Color MenuItemSelected => Theme.ItemSelected;
    public override Color MenuItemSelectedGradientBegin => Theme.ItemSelected;
    public override Color MenuItemSelectedGradientEnd => Theme.ItemSelected;
    public override Color MenuItemPressedGradientBegin => Theme.ItemSelected;
    public override Color MenuItemPressedGradientMiddle => Theme.ItemSelected;
    public override Color MenuItemPressedGradientEnd => Theme.ItemSelected;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
    public override Color ToolStripBorder => Theme.Border;
}

/// <summary>
/// A dark, owner-drawn replacement for ComboBox. Clicking opens a theme-coloured drop-down menu.
/// </summary>
public sealed class UiSelect : Control
{
    private readonly List<string> _items = [];
    private int _selectedIndex = -1;
    private bool _hover;
    private bool _open;
    private ToolStripDropDownMenu? _menu;

    public event EventHandler? SelectedIndexChanged;

    public string Placeholder { get; set; } = "—";

    public IReadOnlyList<string> Items => _items;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int v = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (v == _selectedIndex) return;
            _selectedIndex = v;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : "";

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public UiSelect()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Font = Theme.UiFont(9.4f, FontStyle.Regular);
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = S(32);
    }

    /// <summary>Replaces the item list without raising SelectedIndexChanged.</summary>
    public void SetItems(IEnumerable<string> items, int selectedIndex)
    {
        CloseMenu();
        _items.Clear();
        _items.AddRange(items);
        _selectedIndex = _items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, _items.Count - 1);
        Invalidate();
    }

    /// <summary>Changes the selection without raising SelectedIndexChanged.</summary>
    public void SelectSilently(int index)
    {
        int v = _items.Count == 0 ? -1 : Math.Clamp(index, 0, _items.Count - 1);
        if (v == _selectedIndex) return;
        _selectedIndex = v;
        Invalidate();
    }

    private static readonly Font ItemFont = Theme.UiFont(9.4f, FontStyle.Regular);
    private static readonly Font SelectedFont = Theme.UiFont(9.4f, FontStyle.Bold);

    private void OpenMenu()
    {
        if (!Enabled || _items.Count == 0) return;
        CloseMenu();

        var menu = new ToolStripDropDownMenu
        {
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            ShowImageMargin = false,
            ShowCheckMargin = false,
            AutoSize = true,
            Padding = new Padding(S(4)),
            MinimumSize = new Size(Math.Max(Width, S(120)), 0),
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = true },
        };

        for (int i = 0; i < _items.Count; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                Tag = index,
                AutoSize = true,
                Padding = new Padding(S(8), S(5), S(8), S(5)),
                ForeColor = i == _selectedIndex ? Theme.Accent : Theme.Text,
                Font = i == _selectedIndex ? SelectedFont : ItemFont,
                BackColor = Theme.Input,
            };
            item.Click += (_, _) => OnItemChosen(menu, index);
            menu.Items.Add(item);
        }

        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_menu, menu))
            {
                _open = false;
                Invalidate();
            }
        };

        _menu = menu;
        _open = true;
        Invalidate();
        menu.Show(this, new Point(0, Height + S(2)));
    }

    private void OnItemChosen(ToolStripDropDownMenu menu, int index)
    {
        if (!ReferenceEquals(_menu, menu)) return;
        bool changed = index != _selectedIndex;
        if (changed)
        {
            _selectedIndex = index;
            Invalidate();
        }
        // Let the menu finish its own click/close processing before we dispose it.
        if (IsHandleCreated && !IsDisposed)
        {
            try { BeginInvoke(new Action(CloseMenu)); } catch { /* handle gone */ }
        }
        if (changed) SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    private void CloseMenu()
    {
        var menu = _menu;
        _menu = null;
        _open = false;
        if (menu != null)
        {
            try { menu.Close(); } catch { /* ignore */ }
            try { menu.Dispose(); } catch { /* ignore */ }
        }
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) CloseMenu(); Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            if (_open) CloseMenu(); else OpenMenu();
        }
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_open) { base.OnKeyDown(e); return; }

        if (e.KeyCode is Keys.Space or Keys.Enter || (e.Alt && e.KeyCode == Keys.Down))
        {
            OpenMenu();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
        {
            if (e.KeyCode == Keys.Up) SelectedIndex = _selectedIndex - 1;
            else SelectedIndex = _selectedIndex + 1;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = S(8);
        Color fill = Enabled ? Theme.Input : Color.FromArgb(14, 21, 32);
        Color border = !Enabled ? Theme.BorderSoft : (_open || Focused) ? Theme.Accent : _hover ? Color.FromArgb(66, 92, 122) : Theme.Border;
        using (var path = Theme.RoundRect(rect, radius))
        using (var brush = new SolidBrush(fill))
        {
            g.FillPath(brush, path);
            using var pen = new Pen(border, (_open || Focused) && Enabled ? 1.3f : 1f);
            g.DrawPath(pen, path);
        }

        int rightPad = S(28);
        var textRect = new Rectangle(S(11), 0, Math.Max(0, Width - S(11) - rightPad), Height);
        TextRenderer.DrawText(g, SelectedItem.Length > 0 ? SelectedItem : Placeholder, Font, textRect,
            Enabled ? (SelectedItem.Length > 0 ? Theme.Text : Theme.TextMuted) : Theme.TextDisabled,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Chevron
        float cx = Width - S(15);
        float cy = Height / 2f + S(0.5f);
        float w = S(4);
        using var chevron = new Pen(Enabled ? Theme.TextSecondary : Theme.TextDisabled, Math.Max(1.5f, S(1.6f)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        PointF[] pts = _open
            ? [new PointF(cx - w, cy + w * 0.5f), new PointF(cx, cy - w * 0.6f), new PointF(cx + w, cy + w * 0.5f)]
            : [new PointF(cx - w, cy - w * 0.5f), new PointF(cx, cy + w * 0.6f), new PointF(cx + w, cy - w * 0.5f)];
        g.DrawLines(chevron, pts);

        if (Focused && ShowFocusCues && Enabled)
        {
            int inset = S(3);
            using var focusPen = new Pen(Color.FromArgb(150, Theme.Accent), 1f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(focusPen, inset, inset, Math.Max(0, Width - inset * 2 - 1), Math.Max(0, Height - inset * 2 - 1));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) CloseMenu();
        base.Dispose(disposing);
    }
}

/// <summary>A dark rounded text box with placeholder support.</summary>
public sealed class TextField : Control
{
    private readonly TextBox _box = new();

    public TextField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Height = 32;
        Cursor = Cursors.IBeam;

        _box.BorderStyle = BorderStyle.None;
        _box.BackColor = Theme.Input;
        _box.ForeColor = Theme.Text;
        _box.Font = Theme.UiFont(9.5f, FontStyle.Regular);
        _box.AutoSize = true;

        _box.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        _box.GotFocus += (_, _) => Invalidate();
        _box.LostFocus += (_, _) => Invalidate();
        _box.KeyDown += HandleBoxKeyDown;

        Controls.Add(_box);
    }

    public event KeyEventHandler? BoxKeyDown;

    public TextBox Box => _box;

    private void HandleBoxKeyDown(object? sender, KeyEventArgs e) => BoxKeyDown?.Invoke(this, e);

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _box.Text;
        set => _box.Text = value ?? "";
    }

    public string Placeholder
    {
        get => _box.PlaceholderText;
        set => _box.PlaceholderText = value;
    }

    public int MaxLength
    {
        get => _box.MaxLength;
        set => _box.MaxLength = value;
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        LayoutBox();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutBox();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Height = S(32);
        LayoutBox();
    }

    private void LayoutBox()
    {
        int h = Math.Max(12, _box.PreferredHeight);
        _box.SetBounds(S(11), Math.Max(0, (Height - h) / 2), Math.Max(10, Width - S(20)), h);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        // Keep the child text box enabled so it never falls back to the grey system disabled colours.
        _box.ReadOnly = !Enabled;
        _box.TabStop = Enabled;
        _box.ForeColor = Enabled ? Theme.Text : Theme.TextDisabled;
        _box.BackColor = Enabled ? Theme.Input : Color.FromArgb(14, 21, 32);
        Cursor = Enabled ? Cursors.IBeam : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Enabled) _box.Focus();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (Enabled) _box.Focus();
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(rect, S(8));
        using var fill = new SolidBrush(Enabled ? Theme.Input : Color.FromArgb(14, 21, 32));
        g.FillPath(fill, path);
        bool focus = Enabled && _box.Focused;
        using var pen = new Pen(focus ? Theme.Accent : Enabled ? Theme.Border : Theme.BorderSoft, focus ? 1.3f : 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>The little in-app logo: a rounded tile with two budget bars, matching app.ico.</summary>
public sealed class LogoMark : Control
{
    public LogoMark()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Bg;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(Width, Height);
        float x = (Width - s) / 2f, y = (Height - s) / 2f;

        var rect = new RectangleF(x + s * 0.02f, y + s * 0.02f, s * 0.96f, s * 0.96f);
        using (var bg = Theme.RoundRect(rect, s * 0.23f))
        using (var brush = new LinearGradientBrush(rect, Color.FromArgb(24, 42, 60), Color.FromArgb(9, 16, 26), 90f))
        {
            g.FillPath(brush, bg);
            using var ring = new Pen(Color.FromArgb(44, 76, 98), Math.Max(1f, s * 0.022f));
            g.DrawPath(ring, bg);
        }

        // Top bar: secondary (colour) budget.
        var topTrack = new RectangleF(x + s * 0.16f, y + s * 0.285f, s * 0.68f, s * 0.105f);
        using (var trackBrush = new SolidBrush(Color.FromArgb(30, 52, 72)))
        using (var p = Theme.RoundRect(topTrack, topTrack.Height / 2f))
            g.FillPath(trackBrush, p);
        var topFill = new RectangleF(topTrack.X, topTrack.Y, topTrack.Width * 0.46f, topTrack.Height);
        using (var fillBrush = new LinearGradientBrush(topFill, Color.FromArgb(62, 140, 226), Color.FromArgb(122, 190, 255), 0f))
        using (var p = Theme.RoundRect(topFill, topFill.Height / 2f))
            g.FillPath(fillBrush, p);

        // Main bar: link payload used.
        var track = new RectangleF(x + s * 0.16f, y + s * 0.495f, s * 0.68f, s * 0.22f);
        using (var trackBrush = new SolidBrush(Color.FromArgb(8, 20, 29)))
        using (var p = Theme.RoundRect(track, track.Height / 2f))
        {
            g.FillPath(trackBrush, p);
            using var pen = new Pen(Color.FromArgb(37, 64, 82), Math.Max(0.8f, s * 0.012f));
            g.DrawPath(pen, p);
        }
        float fillW = Math.Max(track.Height, track.Width * 0.70f);
        var fill = new RectangleF(track.X, track.Y, fillW, track.Height);
        using (var fillBrush = new LinearGradientBrush(fill, Color.FromArgb(38, 208, 188), Color.FromArgb(126, 236, 172), 0f))
        using (var p = Theme.RoundRect(fill, fill.Height / 2f))
            g.FillPath(fillBrush, p);
        float kr = track.Height * 0.26f;
        using (var knob = new SolidBrush(Color.FromArgb(236, 255, 248)))
            g.FillEllipse(knob, fill.Right - track.Height * 0.42f - kr, track.Y + track.Height / 2f - kr, kr * 2, kr * 2);

        if (s >= 32)
        {
            using var dotBrush = new SolidBrush(Color.FromArgb(170, 110, 136, 160));
            float dr = s * 0.024f;
            for (int i = 0; i < 3; i++)
                g.FillEllipse(dotBrush, track.X + track.Width * (i / 2f) - dr, y + s * 0.77f - dr, dr * 2, dr * 2);
        }
    }
}

/// <summary>
/// Read-only RichTextBox with its bright native scrollbar switched off; a dark <see cref="TextViewScrollIndicator"/>
/// is drawn beside it instead. Wheel, keyboard and the indicator all scroll through the same line API.
/// </summary>
public sealed class ScrollTextView : RichTextBox
{
    private const int EM_GETFIRSTVISIBLELINE = 0x00CE;
    private const int EM_GETLINECOUNT = 0x00BA;
    private const int EM_LINESCROLL = 0x00B6;

    public event EventHandler? ViewChanged;

    public ScrollTextView()
    {
        BorderStyle = BorderStyle.None;
        ScrollBars = RichTextBoxScrollBars.None;
        WordWrap = true;
        DetectUrls = false;
        ReadOnly = true;
        TabStop = false;
    }

    public int FirstVisibleLine => IsHandleCreated ? (int)NativeInterop.SendMessage(Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero) : 0;
    public int TotalLines => IsHandleCreated ? Math.Max(1, (int)NativeInterop.SendMessage(Handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero)) : 1;
    public int VisibleLines => Math.Max(1, ClientSize.Height / Math.Max(1, Font.Height + 3));
    public int MaxFirstLine => Math.Max(0, TotalLines - VisibleLines);

    public void ScrollToLine(int line)
    {
        if (!IsHandleCreated) return;
        int target = Math.Clamp(line, 0, MaxFirstLine);
        int delta = target - FirstVisibleLine;
        if (delta != 0)
            NativeInterop.SendMessage(Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int step = SystemInformation.MouseWheelScrollLines;
        if (step <= 0) step = Math.Max(1, VisibleLines - 1);
        ScrollToLine(FirstVisibleLine - Math.Sign(e.Delta) * step);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is 0x0115 /* WM_VSCROLL */ or 0x020A /* WM_MOUSEWHEEL */ or 0x0100 /* WM_KEYDOWN */ or 0x0101 /* WM_KEYUP */)
            ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); ViewChanged?.Invoke(this, EventArgs.Empty); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); ViewChanged?.Invoke(this, EventArgs.Empty); }
}

/// <summary>Loads the exe's embedded icon for the window title bar, falling back to a generated one.</summary>
public static class AppIcon
{
    public static Icon? Load()
    {
        try
        {
            string? path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                var icon = Icon.ExtractAssociatedIcon(path);
                if (icon != null) return icon;
            }
        }
        catch { /* fall through to generated icon */ }

        try
        {
            using var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(12, 20, 30));
                using var brush = new SolidBrush(Theme.Accent);
                g.FillRectangle(brush, 10, 34, 44, 14);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
        catch
        {
            return null;
        }
    }
}
