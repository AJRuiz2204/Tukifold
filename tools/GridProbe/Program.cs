using System.Globalization;

namespace GridProbe;

internal static class Program
{
    // Gap between the top of a desktop cell and its icon bitmap at 96 DPI, measured in F0.
    private const int CellTopPadding = 2;

    // STA is required by the Shell COM objects.
    [STAThread]
    private static int Main(string[] args)
    {
        string command = args.Length > 0 ? args[0] : "list";
        try
        {
            switch (command)
            {
                case "list":
                    return List();
                case "draw":
                    return Draw(args);
                case "make-alias-lnk":
                    return MakeAliasLnk(args);
                default:
                    Console.Error.WriteLine("Usage: GridProbe list | draw \"<icon name>\" [cols=5] [rows=3] | make-alias-lnk <aliasExe> <lnkPath>");
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static int List()
    {
        DesktopSnapshot desktop = DesktopProbe.Capture();
        Console.WriteLine($"View HWND (SHELLDLL_DefView): 0x{desktop.ViewHwnd:X}");
        Console.WriteLine($"GetSpacing (px): {desktop.SpacingX} x {desktop.SpacingY}");
        Console.WriteLine($"GetViewModeAndIconSize: {desktop.IconSize}");
        Console.WriteLine($"Icons: {desktop.Icons.Count}");
        Console.WriteLine();

        foreach (DesktopIcon icon in desktop.Icons)
        {
            IconPlacement p = Placement.Resolve(desktop.ViewHwnd, icon.ViewX, icon.ViewY);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{icon.Name}\n  view px   ({icon.ViewX}, {icon.ViewY})\n  screen px ({p.ScreenX}, {p.ScreenY})\n  monitor 0x{p.Monitor:X}  dpi {p.Dpi} ({p.Dpi * 100 / 96}%)\n  dip       ({p.DipX:0.##}, {p.DipY:0.##})"));
        }

        return 0;
    }

    private static int Draw(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("draw needs an icon name");
            return 2;
        }

        string name = args[1];
        int cols = 5;
        int rows = 3;
        foreach (string arg in args.Skip(2))
        {
            string[] parts = arg.Split('=', 2);
            if (parts.Length == 2 && parts[0] == "cols") { cols = int.Parse(parts[1], CultureInfo.InvariantCulture); }
            else if (parts.Length == 2 && parts[0] == "rows") { rows = int.Parse(parts[1], CultureInfo.InvariantCulture); }
            else { Console.Error.WriteLine($"Ignoring unknown argument '{arg}'"); }
        }

        if (cols < 1 || rows < 1)
        {
            Console.Error.WriteLine("cols and rows must be >= 1");
            return 2;
        }

        DesktopSnapshot desktop = DesktopProbe.Capture();
        DesktopIcon? icon = desktop.Icons.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? desktop.Icons.FirstOrDefault(i => i.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (icon is null)
        {
            Console.Error.WriteLine($"No desktop icon matches '{name}'. Run 'list' to see the names.");
            return 1;
        }

        IconPlacement p = Placement.Resolve(desktop.ViewHwnd, icon.ViewX, icon.ViewY);

        // Measured in F0 at 100 %: GetItemPosition is the top-left of the icon bitmap, not of the cell. The bitmap is
        // centered horizontally in the cell and sits a fixed padding below its top, so the cell corner is
        // (x - (spacing - icon) / 2, y - padding). Whether IconSize is logical or physical is what 125-200 % must show:
        // the output prints both candidates and the rectangle uses the physical one.
        int iconPx = (int)Math.Round(desktop.IconSize * p.Dpi / 96.0);
        int offsetX = (desktop.SpacingX - iconPx) / 2;
        int offsetY = (int)Math.Round(CellTopPadding * p.Dpi / 96.0);
        int left = p.ScreenX - offsetX;
        int top = p.ScreenY - offsetY;
        int width = cols * desktop.SpacingX;
        int height = rows * desktop.SpacingY;
        double dpiScale = 96.0 / p.Dpi;

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"""
            Icon '{icon.Name}': view ({icon.ViewX}, {icon.ViewY}), screen ({p.ScreenX}, {p.ScreenY}), dpi {p.Dpi}
            Cell (GetSpacing): {desktop.SpacingX} x {desktop.SpacingY} px; icon size {desktop.IconSize} (as physical: {iconPx} px)
            Offset applied: -{offsetX}, -{offsetY} px (if IconSize were already physical: -{(desktop.SpacingX - desktop.IconSize) / 2})
            Rect px : left {left}, top {top}, {width} x {height}  ({cols} cols x {rows} rows)
            Rect DIP: left {left * dpiScale:0.##}, top {top * dpiScale:0.##}, {width * dpiScale:0.##} x {height * dpiScale:0.##}
            Compare: each red cell must hold one icon centered horizontally, with its label inside the cell.
            Press Enter in this console to close the overlay.
            """));

        Overlay.Run(left, top, cols, rows, desktop.SpacingX, desktop.SpacingY);
        return 0;
    }

    private static int MakeAliasLnk(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("make-alias-lnk needs <aliasExe> <lnkPath>");
            return 2;
        }

        string target = ShortcutMaker.Create(args[1], args[2]);
        Console.WriteLine($"Created {Path.GetFullPath(args[2])} -> {target}");
        if (!File.Exists(target))
        {
            Console.WriteLine("Warning: the alias was not found at that path (File.Exists is false); the test will not be valid until it exists.");
        }

        Console.WriteLine("R3 test: drop a .txt file onto the .lnk. If Notepad opens it, Explorer passes the path to an execution alias target.");
        return 0;
    }
}
