using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WPoint = System.Windows.Point;

namespace SolarEditor;

sealed partial class RoofPlan
{
    // Retain only pixels and metres per decoded pixel. Every plan uses the same world origin.
    sealed record TraceImage(BitmapSource Bitmap, double MetresPerPixel);
    TraceImage? trace;
    bool traceHidden, traceBusy;
    WPoint? traceStart;
    internal bool HasTrace => trace != null;
    internal bool CalibratingTrace { get; private set; }

    internal void CopyTraceFrom(RoofPlan previous)
    {
        trace = previous.trace;
        traceHidden = previous.traceHidden;
        EndCalibration();
        if (Corners.Count < 2) FitTrace();
    }

    double TraceFit(BitmapSource image) =>
        .9 * Math.Min(ActualWidth / image.PixelWidth, ActualHeight / image.PixelHeight);

    internal bool FitTrace()
    {
        if (trace == null || traceHidden || ActualWidth <= 0 || ActualHeight <= 0) return false;
        center = default;
        scale = Math.Clamp(TraceFit(trace.Bitmap) / trace.MetresPerPixel, .25, 400);
        InvalidateVisual();
        return true;
    }

    internal ContextMenu TraceMenu()
    {
        var menu = new ContextMenu();
        var load = new MenuItem { Header = "Load image…", ToolTip = "Local file only. The image is not saved with the project." };
        var calibrate = new MenuItem { Header = "Set scale…", ToolTip = "Pick two points and enter the distance between them in metres." };
        var toggle = new MenuItem();
        var remove = new MenuItem { Header = "Remove" };
        menu.Items.Add(load);
        menu.Items.Add(calibrate);
        menu.Items.Add(toggle);
        menu.Items.Add(remove);
        void Sync()
        {
            load.IsEnabled = !traceBusy;
            calibrate.IsEnabled = toggle.IsEnabled = remove.IsEnabled = !traceBusy && HasTrace;
            toggle.Header = traceHidden ? "Show" : "Hide";
        }
        Sync();
        menu.Opened += (_, _) => Sync();
        load.Click += async (_, _) => await LoadTrace();
        calibrate.Click += (_, _) =>
        {
            if (trace == null) return;
            traceHidden = false;
            traceStart = null;
            CalibratingTrace = true;
            Focus();
            InvalidateVisual();
        };
        toggle.Click += (_, _) => { traceHidden = !traceHidden; EndCalibration(); };
        remove.Click += (_, _) => { trace = null; traceHidden = false; EndCalibration(); };
        return menu;
    }

    async Task LoadTrace()
    {
        if (traceBusy) return;
        var picker = new OpenFileDialog
        {
            Title = "Load local roof plan",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff",
            CheckFileExists = true, Multiselect = false, AddToRecent = false, RestoreDirectory = true
        };
        var window = Window.GetWindow(this);
        if (picker.ShowDialog(window) != true) return;
        EndCalibration();
        traceBusy = true;
        InvalidateVisual();
        try
        {
            string file = picker.FileName;
            if (file.StartsWith(@"\\") || Path.GetPathRoot(file) is not string root ||
                new DriveInfo(root).DriveType == DriveType.Network)
                throw new InvalidDataException("Choose an image on a local drive.");
            var image = await Task.Run(() => DecodeTrace(file));
            if (!IsLoaded || ActualWidth <= 0 || ActualHeight <= 0) return;
            trace = new(image, TraceFit(image) / scale);
            traceHidden = false;
            FitTrace();
            Focus();
        }
        catch (Exception ex)
        {
            if (IsLoaded && window!=null)
                UiTheme.Ask(window, ex is InvalidDataException ? ex.Message :
                    "Could not read this image. Choose a local PNG, JPEG, BMP or TIFF file.",
                    "Roof underlay", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { traceBusy = false; InvalidateVisual(); }
    }

    internal static BitmapSource DecodeTrace(string file)
    {
        using var input = File.OpenRead(file);
        var frame = BitmapFrame.Create(input, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
            BitmapCacheOption.None);
        int w = frame.PixelWidth, h = frame.PixelHeight;
        input.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.StreamSource = input;
        const int longest = 4096;
        if (w > longest && w >= h) image.DecodePixelWidth = longest;
        if (h > longest && h > w) image.DecodePixelHeight = longest;
        image.EndInit();

        // Composite transparent line drawings on white. A detached Gray8 bitmap
        // avoids retaining the decoder, its file stream, or full-colour pixels.
        var pixels = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
        w = pixels.PixelWidth;
        h = pixels.PixelHeight;
        var gray = new byte[w * h];
        const int rows = 128;
        var chunk = new byte[w * 4 * Math.Min(rows, h)];
        for (int y = 0; y < h; y += rows)
        {
            int lines = Math.Min(rows, h - y);
            pixels.CopyPixels(new Int32Rect(0, y, w, lines), chunk, w * 4, 0);
            for (int i = 0, j = y * w; i < w * lines * 4; i += 4, ++j)
            {
                int luminance = (19 * chunk[i] + 183 * chunk[i + 1] + 54 * chunk[i + 2] + 128) >> 8;
                gray[j] = (byte)Math.Min(255, 255 - chunk[i + 3] + luminance);
            }
        }
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, gray, w);
        result.Freeze();
        return result;
    }

    Rect TraceBounds(TraceImage image)
    {
        var origin = Screen(new(0, 0));
        double width = image.Bitmap.PixelWidth * image.MetresPerPixel * scale;
        double height = image.Bitmap.PixelHeight * image.MetresPerPixel * scale;
        return new(origin.X - width / 2, origin.Y - height / 2, width, height);
    }

    internal void DrawTrace(DrawingContext dc)
    {
        if (trace != null && !traceHidden)
        {
            dc.PushOpacity(UiTheme.Dark ? .38 : .48);
            dc.DrawImage(trace.Bitmap, TraceBounds(trace));
            dc.Pop();
        }
    }

    internal void DrawTraceGuide(DrawingContext dc)
    {
        if (!CalibratingTrace && !traceBusy) return;
        if (traceStart is WPoint start)
        {
            var p = Screen(new((float)start.X, (float)start.Y));
            if (cursor is WPoint mouse && !pan)
            {
                dc.DrawLine(new(sheet, 4), p, mouse);
                dc.DrawLine(new(ink, 2) { DashStyle = DashStyles.Dash }, p, mouse);
            }
            dc.DrawEllipse(sheet, new(ink, 2), p, 5, 5);
        }
        string message = traceBusy ? "Loading image…" :
            $"Click the {(traceStart == null ? "first" : "second")} point on the image   ·   Esc to cancel";
        var text = new FormattedText(message, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            font, 13, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        text.MaxTextWidth = Math.Max(1, ActualWidth - 32);
        dc.DrawRoundedRectangle(sheet, new(soft, 1), new(8, 8, text.Width + 16, text.Height + 10), 3, 3);
        dc.DrawText(text, new(16, 13));
    }

    void EndCalibration()
    {
        CalibratingTrace = false;
        traceStart = null;
        InvalidateVisual();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (CalibratingTrace && e.Key == Key.Escape)
        {
            e.Handled = true;
            EndCalibration();
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        if (CalibratingTrace && Closed) InvalidateVisual();
        base.OnPreviewMouseMove(e);
    }

    internal bool TraceClick(MouseButtonEventArgs e)
    {
        if (traceBusy) { e.Handled = true; return true; }
        if (!CalibratingTrace || trace == null || e.ChangedButton == MouseButton.Middle) return false;
        Focus();
        e.Handled = true;
        if (e.ChangedButton == MouseButton.Right) { EndCalibration(); return true; }
        var point = e.GetPosition(this);
        if (pan || e.ChangedButton != MouseButton.Left || !TraceBounds(trace).Contains(point)) return true;
        cursor = point;
        var world = World(point);
        if (traceStart == null)
        {
            traceStart = world;
            InvalidateVisual();
            return true;
        }

        double distance = (world - traceStart.Value).Length;
        if (distance * scale < 2) return true;
        double? metres = TraceDistance(distance);
        EndCalibration();
        if (metres.HasValue) CalibrateTrace(distance, metres.Value);
        Focus();
        return true;
    }

    void CalibrateTrace(double measured, double metres)
    {
        if (trace == null) return;
        trace = trace with { MetresPerPixel = trace.MetresPerPixel * metres / measured };
        if (Corners.Count >= 2 || !FitTrace()) InvalidateVisual();
    }

    double? TraceDistance(double current)
    {
        var dialog = new Window
        {
            Owner = Window.GetWindow(this), Title = "Set image scale", Width = 350,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = UiTheme.Surface, Foreground = ink
        };
        var body = new StackPanel { Margin = new(16) };
        var input = new TextBox { MinHeight = 28, Padding = new(5, 3, 5, 3), Margin = new(0, 6, 0, 7) };
        var hint = new TextBlock { Text = $"Current span  {current:0.###} m", Foreground = soft, TextWrapping = TextWrapping.Wrap };
        var accept = new Button { Content = "Set scale", IsDefault = true, Padding = new(12, 4, 12, 4) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Padding = new(12, 4, 12, 4), Margin = new(0, 0, 6, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 14, 0, 0) };
        body.Children.Add(new TextBlock { Text = "Known distance between the two points (m)" });
        body.Children.Add(input);
        body.Children.Add(hint);
        buttons.Children.Add(cancel);
        buttons.Children.Add(accept);
        body.Children.Add(buttons);
        dialog.Content = body;
        dialog.Loaded += (_, _) => input.Focus();
        double? answer = null;
        accept.Click += (_, _) =>
        {
            if (!double.TryParse(input.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) || value <= 0 || !float.IsFinite((float)value))
            {
                hint.Text = "Enter a positive distance in metres.";
                input.Focus();
                return;
            }
            answer = value;
            dialog.DialogResult = true;
        };
        dialog.ShowDialog();
        return answer;
    }
}
