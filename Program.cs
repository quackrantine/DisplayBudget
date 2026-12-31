using System.Drawing.Imaging;

namespace DisplayBudget;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && Cli.IsCommand(args[0]))
        {
            NativeInterop.AttachConsole(-1);
            if (args[0].Equals("--render-preview", StringComparison.OrdinalIgnoreCase))
                return RenderPreview(args.Skip(1).ToArray());
            if (args[0].Equals("--render-help", StringComparison.OrdinalIgnoreCase))
                return RenderHelp(args.Skip(1).ToArray());
            return Cli.Run(args);
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    /// <summary>
    /// Renders the real window off-screen to a PNG. Used for visual verification and documentation;
    /// it only runs the optimizer when --find is passed and never applies display settings.
    /// </summary>
    private static int RenderPreview(string[] args)
    {
        string? output = null;
        bool find = false;
        OptimizationPriority priority = OptimizationPriority.ColorAccuracy;
        bool noDsc = false;
        bool allowDsc = false;
        string? customHz = null;
        string? linkId = null;
        string? focusButton = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--find":
                    find = true;
                    break;
                case "--no-dsc":
                    noDsc = true;
                    break;
                case "--allow-dsc":
                    allowDsc = true;
                    break;
                case "--hz":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("error: --hz needs a refresh value for the preview."); return 1; }
                    customHz = args[++i];
                    break;
                case "--link":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("error: --link needs a link id for the preview."); return 1; }
                    linkId = args[++i];
                    break;
                case "--priority":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("error: --priority needs color or refresh."); return 1; }
                    string p = args[++i].ToLowerInvariant();
                    priority = p is "refresh" or "max-refresh" or "maxrefresh" ? OptimizationPriority.MaxRefresh : OptimizationPriority.ColorAccuracy;
                    break;
                case "--focus":
                    if (i + 1 >= args.Length) { Console.Error.WriteLine("error: --focus needs a button name for the preview."); return 1; }
                    focusButton = args[++i];
                    break;
                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine($"error: unknown --render-preview option '{args[i]}'.");
                        return 1;
                    }
                    output ??= args[i];
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(output))
        {
            Console.Error.WriteLine("error: --render-preview needs an output PNG path.");
            return 1;
        }

        try
        {
            ApplicationConfiguration.Initialize();
            using var form = new MainForm();
            form.PreviewSetPriority(priority);
            if (linkId != null) form.PreviewSelectLink(linkId);
            // Deterministic previews: No DSC unless the caller explicitly opts into an assumed-DSC picture.
            if (allowDsc && !noDsc) form.PreviewSetAllowDsc();
            else form.PreviewSetNoDsc();
            if (customHz != null) form.PreviewSetCustomHz(customHz);

            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-32000, -32000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();

            if (find)
            {
                form.PreviewFind();
                Application.DoEvents();
            }
            if (focusButton != null) form.PreviewFocus(focusButton);

            // Form.DrawToBitmap paints the whole window (title bar and borders included). Render the full
            // window, then crop the client rectangle so the preview is exactly the 1260 × 860 design canvas.
            using var bitmap = CaptureClient(form);
            SavePng(bitmap, output);
            form.Close();
            Console.WriteLine($"Rendered {bitmap.Width}×{bitmap.Height} preview to {Path.GetFullPath(output)}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: could not render preview: " + ex.Message);
            return 1;
        }
    }

    private static int RenderHelp(string[] args)
    {
        if (args.Length == 0 || args[0].StartsWith("--", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("error: --render-help needs an output PNG path.");
            return 1;
        }

        string output = args[0];
        int previewLines = 0;
        bool startAtDsc = false;
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i].Equals("--lines", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && int.TryParse(args[i + 1], out int lines))
            {
                previewLines = Math.Max(0, lines);
                i++;
            }
            else if (args[i].Equals("--dsc", StringComparison.OrdinalIgnoreCase))
            {
                startAtDsc = true;
            }
        }

        try
        {
            ApplicationConfiguration.Initialize();
            using var dialog = new HelpDialog(startAtDsc);
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-32000, -32000);
            dialog.ShowInTaskbar = false;
            dialog.Show();
            Application.DoEvents();
            if (previewLines > 0) dialog.PreviewScroll(previewLines);
            using var bitmap = CaptureClient(dialog);
            SavePng(bitmap, output);
            dialog.Close();
            Console.WriteLine($"Rendered {bitmap.Width}×{bitmap.Height} help preview to {Path.GetFullPath(output)}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("error: could not render help preview: " + ex.Message);
            return 1;
        }
    }

    private static Bitmap CaptureClient(Form form)
    {
        using var window = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(window, new Rectangle(0, 0, window.Width, window.Height));
        Point clientScreen = form.PointToScreen(Point.Empty);
        int offsetX = Math.Clamp(clientScreen.X - form.Left, 0, Math.Max(0, window.Width - form.ClientSize.Width));
        int offsetY = Math.Clamp(clientScreen.Y - form.Top, 0, Math.Max(0, window.Height - form.ClientSize.Height));
        return window.Clone(new Rectangle(offsetX, offsetY, form.ClientSize.Width, form.ClientSize.Height), window.PixelFormat);
    }

    private static void SavePng(Bitmap bitmap, string output)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        bitmap.Save(output, ImageFormat.Png);
    }
}
