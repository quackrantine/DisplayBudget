using System.Drawing.Drawing2D;

namespace DisplayBudget;

/// <summary>Colours, fonts and small custom-drawn controls for the dark UI.</summary>
public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(10, 14, 21);
    public static readonly Color Card = Color.FromArgb(18, 25, 36);
    public static readonly Color CardHover = Color.FromArgb(24, 35, 50);
    public static readonly Color Input = Color.FromArgb(11, 18, 28);
    public static readonly Color Border = Color.FromArgb(35, 49, 66);
    public static readonly Color BorderSoft = Color.FromArgb(27, 39, 54);

    public static readonly Color Text = Color.FromArgb(240, 245, 252);
    public static readonly Color TextSecondary = Color.FromArgb(164, 178, 198);
    public static readonly Color TextMuted = Color.FromArgb(110, 127, 150);
    public static readonly Color TextDisabled = Color.FromArgb(75, 90, 110);

    public static readonly Color Accent = Color.FromArgb(61, 219, 200);
    public static readonly Color AccentHover = Color.FromArgb(105, 233, 218);
    public static readonly Color AccentPressed = Color.FromArgb(44, 184, 168);
    public static readonly Color AccentInk = Color.FromArgb(5, 32, 29);

    public static readonly Color SecondaryBg = Color.FromArgb(26, 38, 54);
    public static readonly Color SecondaryHover = Color.FromArgb(35, 51, 72);
    public static readonly Color SecondaryPressed = Color.FromArgb(21, 32, 46);

    public static readonly Color Green = Color.FromArgb(67, 217, 151);
    public static readonly Color Blue = Color.FromArgb(94, 167, 255);
    public static readonly Color Amber = Color.FromArgb(255, 184, 92);
    public static readonly Color Red = Color.FromArgb(255, 104, 122);

    public static readonly Color GreenBg = Color.FromArgb(20, 59, 47);
    public static readonly Color BlueBg = Color.FromArgb(23, 52, 82);
    public static readonly Color AmberBg = Color.FromArgb(66, 48, 22);
    public static readonly Color RedBg = Color.FromArgb(72, 29, 39);
    public static readonly Color NeutralBg = Color.FromArgb(30, 43, 60);

    public static readonly Color Track = Color.FromArgb(9, 15, 24);
    public static readonly Color ItemBg = Color.FromArgb(14, 22, 33);
    public static readonly Color ItemSelected = Color.FromArgb(23, 57, 68);

    public static Font UiFont(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color StatusColor(BudgetStatus status) => status switch
    {
        BudgetStatus.FitsUncompressed => Green,
        BudgetStatus.FitsWithDsc => Blue,
        _ => Red,
    };

    public static Color StatusBg(BudgetStatus status) => status switch
    {
        BudgetStatus.FitsUncompressed => GreenBg,
        BudgetStatus.FitsWithDsc => BlueBg,
        _ => RedBg,
    };
}

/// <summary>Rounded, bordered card that paints its own background so the rounded corners sit on the page background.</summary>
public sealed class CardPanel : Panel
{
    public int Radius { get; set; } = 12;
    public Color FillColor { get; set; } = Theme.Card;
    public Color BorderColor { get; set; } = Theme.Border;

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Bg);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = Radius * DeviceDpi / 96f;
        using var path = Theme.RoundRect(rect, radius);
        using var fill = new SolidBrush(FillColor);
        g.FillPath(fill, path);
        using var pen = new Pen(BorderColor, 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>Rounded, bordered container used behind owner-drawn list boxes.</summary>
public sealed class RoundedPanel : Panel
{
    public int Radius { get; set; } = 9;
    public Color FillColor { get; set; } = Theme.Input;
    public Color BorderColor { get; set; } = Theme.Border;

    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Card);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(rect, Radius * DeviceDpi / 96f);
        using var fill = new SolidBrush(FillColor);
        g.FillPath(fill, path);
        using var pen = new Pen(BorderColor, 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>Small rounded status/category badge. Call Set() to change text and colours; it resizes itself.</summary>
public sealed class PillLabel : Control
{
    public Color FillColor { get; set; } = Theme.NeutralBg;

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public PillLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Card;
        ForeColor = Theme.TextSecondary;
        Font = Theme.UiFont(7.9f, FontStyle.Bold);
        TabStop = false;
        Size = new Size(10, 10);
    }

    public void Set(string text, Color fillColor, Color foreColor)
    {
        FillColor = fillColor;
        ForeColor = foreColor;
        Text = text;
        Size = MeasurePill();
        Invalidate();
    }

    private Size MeasurePill()
    {
        var textSize = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new Size(textSize.Width + S(10) * 2, textSize.Height + S(4) * 2);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Size = MeasurePill();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Size = MeasurePill();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0, 0, Width, Height);
        using var path = Theme.RoundRect(rect, Height / 2f);
        using var fill = new SolidBrush(FillColor);
        g.FillPath(fill, path);
        TextRenderer.DrawText(g, Text ?? "", Font, new Rectangle(0, 0, Width, Height), ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

public enum UiButtonKind
{
    Primary,
    Secondary,
    Ghost,
}

/// <summary>Flat, rounded, custom-painted button with hover/pressed/disabled states and keyboard support.</summary>
public sealed class UiButton : Button
{
    private bool _hover, _pressed;
    private bool _previewFocusCues;

    public UiButtonKind Kind { get; set; } = UiButtonKind.Secondary;

    /// <summary>Test hook for --render-preview screenshots; shows the keyboard-focus ring without real focus.</summary>
    internal void PreviewSetFocusCues(bool on) { _previewFocusCues = on; Invalidate(); }

    private float S(float logical) => logical * DeviceDpi / 96f;

    public UiButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Card;
        Font = Theme.UiFont(9.25f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
    protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
    protected override void OnEnabledChanged(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color fill, fore, border = Color.Transparent;
        switch (Kind)
        {
            case UiButtonKind.Primary:
                fill = !Enabled ? Color.FromArgb(26, 52, 50) : _pressed ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
                fore = !Enabled ? Color.FromArgb(78, 108, 104) : Theme.AccentInk;
                break;
            case UiButtonKind.Ghost:
                fill = !Enabled ? Theme.Card : _pressed ? Color.FromArgb(20, 30, 43) : _hover ? Theme.CardHover : Theme.Card;
                fore = !Enabled ? Theme.TextDisabled : _hover ? Theme.Text : Theme.TextSecondary;
                break;
            default:
                fill = !Enabled ? Color.FromArgb(21, 28, 39) : _pressed ? Theme.SecondaryPressed : _hover ? Theme.SecondaryHover : Theme.SecondaryBg;
                fore = !Enabled ? Theme.TextDisabled : Theme.Text;
                border = Enabled ? Color.FromArgb(44, 61, 83) : Color.FromArgb(31, 43, 58);
                break;
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = S(8);
        using (var path = Theme.RoundRect(rect, radius))
        using (var fillBrush = new SolidBrush(fill))
        {
            g.FillPath(fillBrush, path);
            if (border.A > 0)
            {
                using var borderPen = new Pen(border, 1f);
                g.DrawPath(borderPen, path);
            }
        }

        var textRect = new Rectangle(0, 0, Width, Height);
        TextRenderer.DrawText(g, Text ?? "", Font, textRect, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (Enabled && (_previewFocusCues || (Focused && ShowFocusCues)))
        {
            // A solid rounded ring that follows the button shape. The old sharp dotted rectangle poked
            // through the rounded corners and read as stray coloured specks at high DPI.
            float inset = Math.Max(2.5f, S(2.5f));
            var ringRect = new RectangleF(inset, inset, Math.Max(0, Width - inset * 2 - 1f), Math.Max(0, Height - inset * 2 - 1f));
            using var ringPath = Theme.RoundRect(ringRect, Math.Max(2f, radius - inset));
            Color ringColor = Kind == UiButtonKind.Primary ? Color.FromArgb(190, Theme.AccentInk) : Color.FromArgb(215, Theme.Accent);
            using var focusPen = new Pen(ringColor, Math.Max(1.3f, S(1.4f)));
            g.DrawPath(focusPen, ringPath);
        }
    }
}

/// <summary>Two-or-more option pill toggle. Used for the optimizer priority.</summary>
public sealed class SegmentedControl : Control
{
    private string[] _items = [];
    private int _selectedIndex;
    private int _hoverIndex = -1;

    public event EventHandler? SelectedIndexChanged;

    public string[] Items
    {
        get => _items;
        set { _items = value ?? []; if (_selectedIndex >= _items.Length) _selectedIndex = Math.Max(0, _items.Length - 1); Invalidate(); }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int v = _items.Length == 0 ? 0 : Math.Clamp(value, 0, _items.Length - 1);
            if (v == _selectedIndex) return;
            _selectedIndex = v;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public SegmentedControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Font = Theme.UiFont(9.25f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    private int IndexAt(Point p)
    {
        if (_items.Length == 0) return -1;
        int pad = S(3);
        int segW = Math.Max(1, (Width - pad * 2) / _items.Length);
        int idx = (p.X - pad) / segW;
        return Math.Clamp(idx, 0, _items.Length - 1);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = IndexAt(e.Location);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            int idx = IndexAt(e.Location);
            if (idx >= 0) SelectedIndex = idx;
        }
        base.OnMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_items.Length > 0 && e.KeyCode is Keys.Left or Keys.Right)
        {
            int delta = e.KeyCode == Keys.Left ? -1 : 1;
            SelectedIndex = Math.Clamp(_selectedIndex + delta, 0, _items.Length - 1);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_items.Length == 0) return;

        int pad = S(3);
        float radius = S(9);
        var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var outerPath = Theme.RoundRect(outer, radius))
        using (var track = new SolidBrush(Theme.Input))
        {
            g.FillPath(track, outerPath);
            using var border = new Pen(Theme.Border, 1f);
            g.DrawPath(border, outerPath);
        }

        int segW = Math.Max(1, (Width - pad * 2) / _items.Length);
        for (int i = 0; i < _items.Length; i++)
        {
            int x = pad + i * segW;
            int w = i == _items.Length - 1 ? Width - pad - x : segW;
            var segRect = new RectangleF(x, pad, w, Height - pad * 2);
            bool sel = i == _selectedIndex;
            if (sel)
            {
                using var path = Theme.RoundRect(segRect, Math.Max(2f, radius - S(2)));
                using var fill = new SolidBrush(Theme.Accent);
                g.FillPath(fill, path);
                TextRenderer.DrawText(g, _items[i], Font, Rectangle.Round(segRect), Theme.AccentInk,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                if (i == _hoverIndex)
                {
                    using var path = Theme.RoundRect(segRect, Math.Max(2f, radius - S(2)));
                    using var fill = new SolidBrush(Theme.CardHover);
                    g.FillPath(fill, path);
                }
                TextRenderer.DrawText(g, _items[i], Font, Rectangle.Round(segRect), Theme.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        if (Focused && ShowFocusCues)
        {
            float inset = Math.Max(1.5f, S(1.5f));
            var ringRect = new RectangleF(inset, inset, Math.Max(0, Width - inset * 2 - 1f), Math.Max(0, Height - inset * 2 - 1f));
            using var ringPath = Theme.RoundRect(ringRect, Math.Max(2f, S(9) - inset));
            using var pen = new Pen(Color.FromArgb(200, Theme.Accent), Math.Max(1.3f, S(1.4f)));
            g.DrawPath(pen, ringPath);
        }
    }
}

/// <summary>Custom-painted checkbox so it matches the dark theme and remains keyboard accessible.</summary>
public sealed class ToggleCheck : Control
{
    private bool _checked;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public ToggleCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
        Font = Theme.UiFont(9f, FontStyle.Regular);
        Cursor = Cursors.Hand;
        TabStop = true;
        AdjustSize();
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AdjustSize(); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); AdjustSize(); Invalidate(); }

    private void AdjustSize()
    {
        var textSize = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int box = S(18);
        Size = new Size(box + S(8) + textSize.Width + S(2), Math.Max(box, textSize.Height) + S(2));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            Checked = !Checked;
        }
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData == Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled && e.KeyCode == Keys.Space)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int box = S(18);
        var boxRect = new RectangleF(S(1), (Height - box) / 2f, box, box);
        using (var path = Theme.RoundRect(boxRect, S(4)))
        using (var fill = new SolidBrush(Checked ? (Enabled ? Theme.Accent : Color.FromArgb(27, 70, 66)) : Theme.Input))
        {
            g.FillPath(fill, path);
            var borderColor = Checked
                ? (Enabled ? Theme.Accent : Color.FromArgb(44, 112, 104))
                : !Enabled ? Theme.BorderSoft : _hover ? Theme.Accent : Color.FromArgb(70, 92, 118);
            using var pen = new Pen(borderColor, 1.4f);
            g.DrawPath(pen, path);
        }

        if (Checked)
        {
            using var checkPen = new Pen(Enabled ? Theme.AccentInk : Theme.Accent, Math.Max(1.8f, S(2.1f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float x0 = boxRect.X + box * 0.24f, y0 = boxRect.Y + box * 0.52f;
            float x1 = boxRect.X + box * 0.43f, y1 = boxRect.Y + box * 0.71f;
            float x2 = boxRect.X + box * 0.77f, y2 = boxRect.Y + box * 0.30f;
            g.DrawLines(checkPen, [new PointF(x0, y0), new PointF(x1, y1), new PointF(x2, y2)]);
        }

        var textRect = new Rectangle(box + S(9), 0, Math.Max(0, Width - box - S(7)), Height);
        Color textColor = Enabled ? (_hover ? Theme.Text : Theme.TextSecondary) : Checked ? Theme.TextMuted : Theme.TextDisabled;
        TextRenderer.DrawText(g, Text ?? "", Font, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            // Rounded accent ring around just the check box, kept inside the control bounds.
            var ring = new RectangleF(0.5f, (Height - (box + S(4))) / 2f, box + S(4), box + S(4));
            using var ringPath = Theme.RoundRect(ring, S(6));
            using var focusPen = new Pen(Color.FromArgb(210, Theme.Accent), Math.Max(1.3f, S(1.4f)));
            g.DrawPath(focusPen, ringPath);
        }
    }
}

/// <summary>The link-budget bar: how much of the effective link payload is used, coloured by fit status.</summary>
public sealed class BudgetBar : Control
{
    private double _usedGbps;
    private double _effectiveGbps = 1;
    private BudgetStatus _status = BudgetStatus.FitsUncompressed;

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public BudgetBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Card;
        Height = S(22);
        TabStop = false;
    }

    public void Set(double usedGbps, double effectiveGbps, BudgetStatus status)
    {
        _usedGbps = usedGbps;
        _effectiveGbps = Math.Max(1e-9, effectiveGbps);
        _status = status;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = Height;
        float radius = h / 2f;
        var track = new RectangleF(0.5f, 0.5f, Width - 1.5f, h - 1.5f);

        using (var path = Theme.RoundRect(track, radius))
        using (var fill = new SolidBrush(Theme.Track))
        {
            g.FillPath(fill, path);
        }

        // Subtle 25 / 50 / 75 % tick marks inside the track.
        float innerLeft = track.X + radius;
        float innerRight = track.Right - radius;
        using (var tickPen = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
        {
            for (int i = 1; i <= 3; i++)
            {
                float x = track.X + track.Width * i / 4f;
                g.DrawLine(tickPen, x, track.Y + h * 0.28f, x, track.Bottom - h * 0.28f);
            }
        }

        double fraction = Math.Clamp(_usedGbps / _effectiveGbps, 0.0, 1.0);
        if (fraction > 0.0005)
        {
            float fillW = (float)(track.Width * fraction);
            fillW = Math.Max(fillW, h); // keep a clean rounded cap for tiny usage
            fillW = Math.Min(fillW, track.Width);
            var fillRect = new RectangleF(track.X, track.Y, fillW, track.Height);
            Color c1, c2;
            switch (_status)
            {
                case BudgetStatus.FitsUncompressed:
                    c1 = Color.FromArgb(36, 190, 170); c2 = Color.FromArgb(81, 230, 178);
                    break;
                case BudgetStatus.FitsWithDsc:
                    c1 = Color.FromArgb(58, 130, 246); c2 = Color.FromArgb(100, 183, 255);
                    break;
                default:
                    c1 = Color.FromArgb(228, 66, 88); c2 = Color.FromArgb(255, 143, 88);
                    break;
            }
            using var fillPath = Theme.RoundRect(fillRect, radius - 0.5f);
            using var gradient = new LinearGradientBrush(new RectangleF(track.X, track.Y, Math.Max(2f, fillW), track.Height), c1, c2, LinearGradientMode.Horizontal);
            g.FillPath(gradient, fillPath);
        }

        using var border = new Pen(Color.FromArgb(38, 54, 76), 1f);
        using var trackPath = Theme.RoundRect(track, radius);
        g.DrawPath(border, trackPath);
    }
}

/// <summary>A clickable alternative in the optimizer result: tag, title and a compact budget line.</summary>
public sealed class AltRow : Control
{
    private readonly Font _tagFont = Theme.UiFont(6.9f, FontStyle.Bold);
    private readonly Font _titleFont = Theme.UiFont(8.8f, FontStyle.Bold);
    private readonly Font _subFont = Theme.UiFont(7.9f, FontStyle.Regular);
    private bool _hover;
    private bool _selected;

    public string TagText { get; set; } = "";
    public string TitleText { get; set; } = "";
    public string SubtitleText { get; set; } = "";

    public bool Selected
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; Invalidate(); } }
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public AltRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color fillColor = _selected ? Theme.ItemSelected : _hover ? Theme.CardHover : Theme.ItemBg;
        Color borderColor = _selected ? Theme.Accent : _hover ? Color.FromArgb(66, 92, 122) : Theme.BorderSoft;
        using (var path = Theme.RoundRect(rect, S(9)))
        using (var fill = new SolidBrush(fillColor))
        {
            g.FillPath(fill, path);
            using var border = new Pen(borderColor, _selected ? 1.4f : 1f);
            g.DrawPath(border, path);
        }

        int left = S(11);
        int width = Math.Max(0, Width - S(22));
        int tagH = S(12), titleH = S(17), subH = S(15);
        int y = Math.Max(S(2), (Height - (tagH + S(2) + titleH + S(2) + subH)) / 2);

        TextRenderer.DrawText(g, TagText, _tagFont, new Rectangle(left, y, width, tagH), _selected ? Theme.Accent : Color.FromArgb(122, 178, 255),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        y += tagH + S(2);
        TextRenderer.DrawText(g, TitleText, _titleFont, new Rectangle(left, y, width, titleH), Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        y += titleH + S(2);
        TextRenderer.DrawText(g, SubtitleText, _subFont, new Rectangle(left, y, width, subH), Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            float inset = Math.Max(2.5f, S(2.5f));
            var ringRect = new RectangleF(inset, inset, Math.Max(0, Width - inset * 2 - 1f), Math.Max(0, Height - inset * 2 - 1f));
            using var ringPath = Theme.RoundRect(ringRect, Math.Max(2f, S(9) - inset));
            using var focusPen = new Pen(Color.FromArgb(210, Theme.Accent), Math.Max(1.3f, S(1.4f)));
            g.DrawPath(focusPen, ringPath);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tagFont.Dispose();
            _titleFont.Dispose();
            _subFont.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Owner-drawn ListBox for the detected monitor modes.</summary>
public sealed class ModeListBox : ListBox
{
    public ModeListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Input;
        ForeColor = Theme.TextSecondary;
        IntegralHeight = false;
        Font = Theme.UiFont(9f, FontStyle.Regular);
        ItemHeight = 26;
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    /// <summary>Raised after the list scrolls natively (wheel, keys, selection) so a custom scrollbar can repaint.</summary>
    public event EventHandler? ViewChanged;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int h = S(27);
        if (ItemHeight != h) ItemHeight = h;
        HideNativeScrollBar();
    }

    /// <summary>The native ListBox scrollbar is system-coloured (bright white on a dark UI), so hide it and draw our own.</summary>
    public void HideNativeScrollBar()
    {
        if (IsHandleCreated)
        {
            try { NativeInterop.ShowScrollBar(Handle, 1 /* SB_VERT */, false); } catch { /* cosmetic */ }
        }
    }

    public int VisibleCount => Math.Max(1, ClientSize.Height / Math.Max(1, ItemHeight));
    public int MaxTopIndex => Math.Max(0, Items.Count - VisibleCount);

    public void SetTopIndex(int index)
    {
        int v = Math.Clamp(index, 0, MaxTopIndex);
        if (TopIndex != v) TopIndex = v;
        ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // With the native scrollbar hidden, scroll explicitly so the wheel step is predictable and never doubled.
        int step = SystemInformation.MouseWheelScrollLines;
        if (step <= 0) step = Math.Max(1, VisibleCount - 1); // "scroll one page" setting
        SetTopIndex(TopIndex - Math.Sign(e.Delta) * step);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is 0x0115 /* WM_VSCROLL */ or 0x020A /* WM_MOUSEWHEEL */ or 0x0100 /* WM_KEYDOWN */ or 0x0101 /* WM_KEYUP */)
            ViewChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Text of the row that should be drawn in the accent colour (the live signal).</summary>
    public string? HighlightText { get; set; }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var g = e.Graphics;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(selected ? Theme.ItemSelected : Theme.Input))
            g.FillRectangle(bg, e.Bounds);
        string text = GetItemText(Items[e.Index]) ?? "";
        var textRect = new Rectangle(e.Bounds.X + S(10), e.Bounds.Y, Math.Max(0, e.Bounds.Width - S(16)), e.Bounds.Height);
        Color fore = HighlightText != null && text == HighlightText ? Theme.Accent : selected ? Color.FromArgb(234, 255, 252) : Theme.TextSecondary;
        TextRenderer.DrawText(g, text, Font, textRect, fore,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = IndexFromPoint(e.Location);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
    }

    private int _hoverIndex = -1;

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverIndex = -1;
        Invalidate();
    }
}

/// <summary>A slim dark scrollbar drawn beside a <see cref="ModeListBox"/> whose native scrollbar is hidden.</summary>
public sealed class ListScrollIndicator : Control
{
    private readonly ModeListBox _list;
    private bool _hover;
    private bool _dragging;
    private float _dragOffset;

    public ListScrollIndicator(ModeListBox list)
    {
        _list = list;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Input;
        TabStop = false;
        _list.ViewChanged += (_, _) => Invalidate();
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    private RectangleF TrackRect
    {
        get
        {
            float w = Math.Max(S(3), S(4));
            return new RectangleF((Width - w) / 2f, S(2), w, Math.Max(1, Height - S(4)));
        }
    }

    private (RectangleF Thumb, bool Needed) ThumbRect()
    {
        var track = TrackRect;
        int count = _list.Items.Count;
        int visible = _list.VisibleCount;
        int maxTop = _list.MaxTopIndex;
        if (count <= visible || maxTop <= 0) return (RectangleF.Empty, false);

        float thumbH = Math.Max(S(26), track.Height * Math.Min(1f, (float)visible / count));
        thumbH = Math.Min(thumbH, track.Height);
        float travel = track.Height - thumbH;
        float t = Math.Clamp((float)_list.TopIndex / maxTop, 0f, 1f);
        return (new RectangleF(track.X, track.Y + travel * t, track.Width, thumbH), true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Input);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = TrackRect;
        using (var trackBrush = new SolidBrush(Color.FromArgb(20, 31, 46)))
        using (var trackPath = Theme.RoundRect(track, track.Width / 2f))
            g.FillPath(trackBrush, trackPath);

        var (thumb, needed) = ThumbRect();
        if (!needed) return;

        Color color = _dragging ? Theme.Accent : _hover ? Color.FromArgb(92, 121, 153) : Color.FromArgb(64, 86, 112);
        using var brush = new SolidBrush(color);
        using var path = Theme.RoundRect(thumb, thumb.Width / 2f);
        g.FillPath(brush, path);
    }

    private void JumpTo(float y)
    {
        var (thumb, needed) = ThumbRect();
        if (!needed) return;
        var track = TrackRect;
        float travel = track.Height - thumb.Height;
        if (travel <= 0) return;
        float top = Math.Clamp(y - thumb.Height / 2f, track.Y, track.Y + travel);
        float t = (top - track.Y) / travel;
        _list.SetTopIndex((int)Math.Round(t * _list.MaxTopIndex));
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var (thumb, needed) = ThumbRect();
            if (needed)
            {
                if (e.Y >= thumb.Top && e.Y <= thumb.Bottom)
                {
                    _dragging = true;
                    _dragOffset = e.Y - thumb.Top;
                    Capture = true;
                }
                else
                {
                    JumpTo(e.Y);
                }
                Invalidate();
            }
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            var (thumb, needed) = ThumbRect();
            if (needed)
            {
                var track = TrackRect;
                float travel = track.Height - thumb.Height;
                if (travel > 0)
                {
                    float top = Math.Clamp(e.Y - _dragOffset, track.Y, track.Y + travel);
                    float t = (top - track.Y) / travel;
                    _list.SetTopIndex((int)Math.Round(t * _list.MaxTopIndex));
                }
            }
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            Invalidate();
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        _list.SetTopIndex(_list.TopIndex - Math.Sign(e.Delta) * Math.Max(1, SystemInformation.MouseWheelScrollLines <= 0 ? _list.VisibleCount : SystemInformation.MouseWheelScrollLines));
        Invalidate();
        base.OnMouseWheel(e);
    }
}

/// <summary>Slim dark scrollbar for a <see cref="ScrollTextView"/> whose native scrollbar is hidden.</summary>
public sealed class TextViewScrollIndicator : Control
{
    private readonly ScrollTextView _view;
    private bool _hover;
    private bool _dragging;
    private float _dragOffset;

    public TextViewScrollIndicator(ScrollTextView view)
    {
        _view = view;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Input;
        TabStop = false;
        _view.ViewChanged += (_, _) => Invalidate();
    }

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    private RectangleF TrackRect
    {
        get
        {
            float w = Math.Max(S(3), S(4));
            return new RectangleF((Width - w) / 2f, S(2), w, Math.Max(1, Height - S(4)));
        }
    }

    private (RectangleF Thumb, bool Needed) ThumbRect()
    {
        var track = TrackRect;
        int total = _view.TotalLines;
        int visible = _view.VisibleLines;
        int maxTop = _view.MaxFirstLine;
        if (maxTop <= 0 || total <= visible) return (RectangleF.Empty, false);

        float thumbH = Math.Max(S(28), track.Height * Math.Min(1f, (float)visible / total));
        thumbH = Math.Min(thumbH, track.Height);
        float travel = track.Height - thumbH;
        float t = Math.Clamp((float)_view.FirstVisibleLine / maxTop, 0f, 1f);
        return (new RectangleF(track.X, track.Y + travel * t, track.Width, thumbH), true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Input);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = TrackRect;
        using (var trackBrush = new SolidBrush(Color.FromArgb(20, 31, 46)))
        using (var trackPath = Theme.RoundRect(track, track.Width / 2f))
            g.FillPath(trackBrush, trackPath);

        var (thumb, needed) = ThumbRect();
        if (!needed) return;

        Color color = _dragging ? Theme.Accent : _hover ? Color.FromArgb(92, 121, 153) : Color.FromArgb(64, 86, 112);
        using var brush = new SolidBrush(color);
        using var path = Theme.RoundRect(thumb, thumb.Width / 2f);
        g.FillPath(brush, path);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var (thumb, needed) = ThumbRect();
            if (needed)
            {
                if (e.Y >= thumb.Top && e.Y <= thumb.Bottom)
                {
                    _dragging = true;
                    _dragOffset = e.Y - thumb.Top;
                    Capture = true;
                }
                else
                {
                    JumpTo(e.Y);
                }
                Invalidate();
            }
        }
        base.OnMouseDown(e);
    }

    private void JumpTo(float y)
    {
        var (thumb, needed) = ThumbRect();
        if (!needed) return;
        var track = TrackRect;
        float travel = track.Height - thumb.Height;
        if (travel <= 0) return;
        float top = Math.Clamp(y - thumb.Height / 2f, track.Y, track.Y + travel);
        float t = (top - track.Y) / travel;
        _view.ScrollToLine((int)Math.Round(t * _view.MaxFirstLine));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            var (thumb, needed) = ThumbRect();
            if (needed)
            {
                var track = TrackRect;
                float travel = track.Height - thumb.Height;
                if (travel > 0)
                {
                    float top = Math.Clamp(e.Y - _dragOffset, track.Y, track.Y + travel);
                    float t = (top - track.Y) / travel;
                    _view.ScrollToLine((int)Math.Round(t * _view.MaxFirstLine));
                }
            }
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            Invalidate();
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int step = SystemInformation.MouseWheelScrollLines;
        if (step <= 0) step = Math.Max(1, _view.VisibleLines - 1);
        _view.ScrollToLine(_view.FirstVisibleLine - Math.Sign(e.Delta) * step);
        base.OnMouseWheel(e);
    }
}

/// <summary>Dashed empty-state box for the optimizer result area.</summary>
public sealed class PlaceholderPanel : Control
{
    private string _headline = "";
    private string _body = "";
    private readonly Font _headlineFont = Theme.UiFont(10f, FontStyle.Bold);
    private readonly Font _bodyFont = Theme.UiFont(8.7f, FontStyle.Regular);

    private int S(float logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    public PlaceholderPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Card;
    }

    public void Set(string headline, string body)
    {
        _headline = headline;
        _body = body;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(rect, S(10));
        using (var fill = new SolidBrush(Color.FromArgb(14, 21, 32))) g.FillPath(fill, path);
        using (var border = new Pen(Color.FromArgb(37, 53, 73), 1f) { DashStyle = DashStyle.Dash }) g.DrawPath(border, path);

        int pad = S(22);
        int y = Math.Max(S(10), (Height - S(66)) / 2);
        TextRenderer.DrawText(g, _headline, _headlineFont, new Rectangle(pad, y, Math.Max(0, Width - pad * 2), S(24)), Theme.TextSecondary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        var bodyRect = new Rectangle(pad, y + S(26), Math.Max(0, Width - pad * 2), Math.Max(S(20), Height - y - S(36)));
        TextRenderer.DrawText(g, _body, _bodyFont, bodyRect, Theme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _headlineFont.Dispose(); _bodyFont.Dispose(); }
        base.Dispose(disposing);
    }
}
