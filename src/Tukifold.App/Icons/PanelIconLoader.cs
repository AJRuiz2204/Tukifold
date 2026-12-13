using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Tukifold.Shell.Icons;
using Serilog;

namespace Tukifold.App.Icons;

/// <summary>One icon to load: the Shell parsing name of the app and what to do with the image on the UI thread.</summary>
internal sealed record PanelIconRequest(string ParsingName, Action<BitmapSource> Deliver);

/// <summary>
/// Loads the real icons of an open panel's apps (pending since F2). Runs on its own short-lived STA thread, like
/// <see cref="IconComposer"/>: extraction may load shell extensions and block, and must never hold up the panel
/// (RNF-01). Each icon is handed to the UI thread as soon as it is ready, so the initials are replaced one by one.
/// </summary>
internal static class PanelIconLoader
{
    /// <summary>The icon box in the panel, in DIP (Themes/Panel.xaml, <c>Panel.IconPlaceholder</c>).</summary>
    public const double IconSizeDip = 32;

    private static readonly ILogger Logger = Log.ForContext(typeof(PanelIconLoader));

    /// <summary>Physical pixels of the icon box on a monitor with this scale (1.0 at 100 %), so icons are crisp.</summary>
    public static int PixelSizeFor(double scale) =>
        Math.Clamp((int)Math.Ceiling(IconSizeDip * (double.IsFinite(scale) && scale > 0 ? scale : 1)), 16, 256);

    /// <remarks>
    /// <para>One unreadable icon must not cost the others theirs.</para>
    /// <para>Cosmetic: the initials stay. Logged so a broken shell extension shows up in the log.</para>
    /// </remarks>
    public static void Start(IReadOnlyList<PanelIconRequest> requests, int pixels, Dispatcher dispatcher, CancellationToken cancellation)
    {
        if (requests.Count == 0)
        {
            return;
        }

        Task<int> task = StaThread.Run("Tukifold panel icons", () =>
        {
            int loaded = 0;
            foreach (PanelIconRequest request in requests)
            {
                if (cancellation.IsCancellationRequested)
                {
                    break;
                }

                BitmapSource? image;
                try
                {
                    image = Load(request.ParsingName, pixels);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException or ExternalException)
                {
                    Logger.Warning(ex, "Could not load the icon of {Target}", request.ParsingName);
                    continue;
                }

                if (image is null)
                {
                    continue;
                }

                loaded++;
                dispatcher.BeginInvoke(() => request.Deliver(image), DispatcherPriority.Background);
            }

            return loaded;
        });

        _ = task.ContinueWith(
            t =>
            {
                if (t.IsFaulted)
                {
                    Logger.Warning(t.Exception, "Loading panel icons failed");
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <remarks>
    /// <para>ShellImage is premultiplied BGRA, which is exactly Pbgra32.</para>
    /// <para>BIGGERSIZEOK may hand back a 256 px image; keeping only the size on screen keeps the cache small (RNF-02).</para>
    /// <para>Frozen: created on this thread, drawn on the UI thread.</para>
    /// </remarks>
    private static BitmapSource? Load(string parsingName, int pixels)
    {
        ShellImage? image = IconExtractor.TryGetImage(parsingName, pixels);
        if (image is null)
        {
            Logger.Debug("No shell image for {Target}", parsingName);
            return null;
        }

        BitmapSource bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Pbgra32, null, image.Bgra, image.Width * 4);

        if (image.Width > pixels || image.Height > pixels)
        {
            double scale = (double)pixels / Math.Max(image.Width, image.Height);
            bitmap = new WriteableBitmap(new TransformedBitmap(bitmap, new ScaleTransform(scale, scale)));
        }

        bitmap.Freeze();
        return bitmap;
    }
}
