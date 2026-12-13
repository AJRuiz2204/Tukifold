using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GridProbe;

// Click-through topmost window that paints the cols x rows grid with GDI. The process is PerMonitorV2, so the
// window rectangle is in physical screen pixels, the same space as ClientToScreen results.
internal static unsafe class Overlay
{
    private const string ClassName = "GridProbeOverlay";
    private const uint WmDestroy = 0x0002;
    private const uint WmPaint = 0x000F;
    private const uint WmClose = 0x0010;
    private const uint KeyColor = 0x00FF00FF; // COLORREF is 0x00BBGGRR: magenta, never drawn so it is the transparent key
    private const uint RedColor = 0x000000FF;

    // Static field: the native side keeps only a function pointer, so the GC must not collect the delegate.
    private static readonly WNDPROC s_wndProc = WndProc;

    private static int s_cols;
    private static int s_rows;
    private static int s_cellWidth;
    private static int s_cellHeight;

    public static void Run(int left, int top, int cols, int rows, int cellWidth, int cellHeight)
    {
        s_cols = cols;
        s_rows = rows;
        s_cellWidth = cellWidth;
        s_cellHeight = cellHeight;
        int width = cols * cellWidth;
        int height = rows * cellHeight;

        HBRUSH keyBrush = PInvoke.CreateSolidBrush(new COLORREF(KeyColor));

        HWND hwnd;
        fixed (char* className = ClassName)
        {
            // The delegate field makes WNDCLASSEXW a marshaled struct, so CsWin32 takes it by `in`, not by pointer.
            WNDCLASSEXW windowClass = new()
            {
                cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = s_wndProc,
                hbrBackground = keyBrush,
                lpszClassName = className,
            };
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                throw new InvalidOperationException("RegisterClassEx failed");
            }

            // hInstance left null on purpose: the class is registered with null too, so both resolve to the exe.
            hwnd = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_LAYERED
                | WINDOW_EX_STYLE.WS_EX_TRANSPARENT
                | WINDOW_EX_STYLE.WS_EX_TOPMOST
                | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW
                | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                className,
                className,
                WINDOW_STYLE.WS_POPUP,
                left,
                top,
                width,
                height,
                HWND.Null,
                HMENU.Null,
                HINSTANCE.Null,
                null);
        }

        if (hwnd == HWND.Null)
        {
            throw new InvalidOperationException("CreateWindowEx failed");
        }

        PInvoke.SetLayeredWindowAttributes(hwnd, new COLORREF(KeyColor), 0, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_COLORKEY);
        PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);

        nint hwndValue = (nint)hwnd.Value;
        Thread reader = new(() =>
        {
            Console.ReadLine();
            PInvoke.PostMessage(new HWND(hwndValue), WmClose, new WPARAM(0), new LPARAM(0));
        })
        { IsBackground = true };
        reader.Start();

        MSG message;
        while (PInvoke.GetMessage(&message, HWND.Null, 0, 0).Value > 0)
        {
            PInvoke.TranslateMessage(&message);
            PInvoke.DispatchMessage(&message);
        }

        PInvoke.DeleteObject(new HGDIOBJ(keyBrush.Value));
    }

    private static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case WmPaint:
                Paint(hwnd);
                return new LRESULT(0);
            case WmClose:
                PInvoke.DestroyWindow(hwnd);
                return new LRESULT(0);
            case WmDestroy:
                PInvoke.PostQuitMessage(0);
                return new LRESULT(0);
            default:
                return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
        }
    }

    private static void Paint(HWND hwnd)
    {
        PAINTSTRUCT paint;
        HDC hdc = PInvoke.BeginPaint(hwnd, &paint);

        int width = s_cols * s_cellWidth;
        int height = s_rows * s_cellHeight;

        HPEN thin = PInvoke.CreatePen(PEN_STYLE.PS_SOLID, 1, new COLORREF(RedColor));
        HPEN thick = PInvoke.CreatePen(PEN_STYLE.PS_SOLID, 3, new COLORREF(RedColor));
        HGDIOBJ original = PInvoke.SelectObject(hdc, new HGDIOBJ(thin.Value));

        for (int column = 1; column < s_cols; column++)
        {
            PInvoke.MoveToEx(hdc, column * s_cellWidth, 0, null);
            PInvoke.LineTo(hdc, column * s_cellWidth, height);
        }

        for (int row = 1; row < s_rows; row++)
        {
            PInvoke.MoveToEx(hdc, 0, row * s_cellHeight, null);
            PInvoke.LineTo(hdc, width, row * s_cellHeight);
        }

        // Border inset by 1 px so the 3 px pen stays inside the window instead of being clipped.
        PInvoke.SelectObject(hdc, new HGDIOBJ(thick.Value));
        PInvoke.MoveToEx(hdc, 1, 1, null);
        PInvoke.LineTo(hdc, width - 2, 1);
        PInvoke.LineTo(hdc, width - 2, height - 2);
        PInvoke.LineTo(hdc, 1, height - 2);
        PInvoke.LineTo(hdc, 1, 1);

        PInvoke.SelectObject(hdc, original);
        PInvoke.DeleteObject(new HGDIOBJ(thin.Value));
        PInvoke.DeleteObject(new HGDIOBJ(thick.Value));
        PInvoke.EndPaint(hwnd, &paint);
    }
}
