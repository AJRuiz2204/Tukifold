using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tukifold.Core.Icons;
using Tukifold.Core.Models;
using Tukifold.Shell.Icons;
using Tukifold.Shell.Launch;
using Serilog;

namespace Tukifold.App.Icons;

/// <summary>
/// Draws a folder's 2×2 composite icon (RF-02) and writes it as a multi-resolution <c>.ico</c> named
/// <c>{id}-{hash}.ico</c>, so a change in content is a change in file name and Explorer's icon cache cannot serve the
/// old one (R8).
/// </summary>
internal sealed class IconComposer
{
    /// <summary>Every size Explorer may ask for, from the small list view to the largest desktop icons (R15).</summary>
    public static IReadOnlyList<int> Sizes { get; } = [16, 24, 32, 48, 64, 256];

    /// <remarks>
    /// One extraction per item at the largest size; every smaller cell is a high-quality downscale of it.
    /// shortcut: tiny cells (16–24 px icons) could look sharper drawn from the app's own 16/32 px icon; extract a
    /// second, small image per item if users report blurry small icons.
    /// </remarks>
    private const int SourceImageSize = 256;

    private static readonly ILogger Logger = Log.ForContext<IconComposer>();

    private static readonly Brush BackgroundBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xB8, 0xF2, 0xF2, 0xF2)));
    private static readonly Brush EmptyCellBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x26, 0x00, 0x00, 0x00)));
    private static readonly Color BorderColor = Color.FromArgb(0x40, 0x00, 0x00, 0x00);

    private readonly string _directory;

    public IconComposer(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
    }

    /// <summary>Where the icon for the folder's current content lives (or would live).</summary>
    public string IconPathFor(Folder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return Path.Combine(_directory, IconFileName.For(folder.Id, folder.Items, Sizes));
    }

    /// <summary>
    /// Composes and writes the icon on a background STA thread. Returns its path, or <see langword="null"/> if it could
    /// not be written (logged). Items whose image cannot be read are drawn as empty cells.
    /// </summary>
    /// <param name="storageDirectory">Full path of the folder's storage directory, to find its Win32 shortcuts.</param>
    public Task<string?> ComposeAsync(Folder folder, string? storageDirectory)
    {
        ArgumentNullException.ThrowIfNull(folder);
        string path = IconPathFor(folder);
        return StaThread.Run("Tukifold icon composer", () => Compose(folder, storageDirectory, path));
    }

    /// <summary>
    /// Deletes this folder's older icons. Call only after the <c>.lnk</c> points at <paramref name="keepPath"/>, so the
    /// desktop never references a deleted file. <see langword="null"/> deletes them all (the folder is gone).
    /// </summary>
    /// <remarks>Only disk space is lost; the next regeneration tries again.</remarks>
    public void DeleteStale(Guid folderId, string? keepPath)
    {
        string? keep = keepPath is null ? null : Path.GetFileName(keepPath);
        try
        {
            if (!Directory.Exists(_directory))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(_directory, $"{folderId:N}-*{IconFileName.Extension}"))
            {
                string name = Path.GetFileName(file);
                if (IconFileName.BelongsTo(name, folderId) && !string.Equals(name, keep, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                    Logger.Information("Deleted stale icon {Icon}", name);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warning(ex, "Could not delete stale icons of folder {FolderId}", folderId);
        }
    }

    /// <remarks>Swapped in whole: Explorer may read the file the moment the .lnk points at it.</remarks>
    private static string? Compose(Folder folder, string? storageDirectory, string path)
    {
        try
        {
            BitmapSource?[] thumbnails = folder.Items
                .Take(IconFileName.ItemsInIcon)
                .Select(item => LoadThumbnail(item, storageDirectory))
                .ToArray();

            IcoImage[] images = Sizes.Select(size => new IcoImage(size, size, RenderPng(thumbnails, size))).ToArray();

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            using (FileStream stream = new(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                IcoWriter.Write(stream, images);
            }

            File.Move(temp, path, overwrite: true);
            Logger.Information("Composed icon {Icon} for folder {FolderId} ({Count} item(s))", Path.GetFileName(path), folder.Id, thumbnails.Length);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ExternalException
                                       or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            Logger.Error(ex, "Could not compose the icon of folder {FolderId}", folder.Id);
            return null;
        }
    }

    /// <remarks>ShellImage is premultiplied BGRA, which is exactly Pbgra32.</remarks>
    private static BitmapSource? LoadThumbnail(FolderItem item, string? storageDirectory)
    {
        string? parsingName = AppLauncher.TryResolveParsingName(item, storageDirectory);
        if (parsingName is null)
        {
            Logger.Warning("Item {Item} has no valid target; drawn as an empty cell", item.DisplayName);
            return null;
        }

        ShellImage? image = IconExtractor.TryGetImage(parsingName, SourceImageSize);
        if (image is null)
        {
            Logger.Warning("No shell image for {Item} ({Target}); drawn as an empty cell", item.DisplayName, parsingName);
            return null;
        }

        BitmapSource bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Pbgra32, null, image.Bgra, image.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    /// <remarks>96 DPI: one DIP per pixel, so the drawing coordinates are pixel coordinates of this icon size.</remarks>
    private static byte[] RenderPng(IReadOnlyList<BitmapSource?> thumbnails, int size)
    {
        DrawingVisual visual = new();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (DrawingContext context = visual.RenderOpen())
        {
            Draw(context, thumbnails, size);
        }

        RenderTargetBitmap target = new(size, size, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);

        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using MemoryStream stream = new();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <remarks>
    /// Rounded translucent tile, like a folder on an Android home screen; the border only where it is visible.
    /// </remarks>
    private static void Draw(DrawingContext context, IReadOnlyList<BitmapSource?> thumbnails, int size)
    {
        double s = size;

        Pen? border = s >= 32 ? Frozen(new Pen(new SolidColorBrush(BorderColor), Math.Max(1, s / 64))) : null;
        double inset = border is null ? 0 : border.Thickness / 2;
        Rect tile = new(inset, inset, s - (2 * inset), s - (2 * inset));
        double tileRadius = s * 0.22;
        context.DrawRoundedRectangle(BackgroundBrush, border, tile, tileRadius, tileRadius);

        double padding = s * 0.14;
        double gap = s * 0.06;
        double cell = (s - (2 * padding) - gap) / 2;
        double cellRadius = cell * 0.2;

        for (int i = 0; i < IconFileName.ItemsInIcon; i++)
        {
            int column = i % 2;
            int row = i / 2;
            Rect rect = new(padding + (column * (cell + gap)), padding + (row * (cell + gap)), cell, cell);

            if (i < thumbnails.Count && thumbnails[i] is { } thumbnail)
            {
                context.DrawImage(thumbnail, rect);
            }
            else
            {
                context.DrawRoundedRectangle(EmptyCellBrush, null, rect, cellRadius, cellRadius);
            }
        }
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
