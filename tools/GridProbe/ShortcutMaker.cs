using System.Runtime.InteropServices;

namespace GridProbe;

// R3 probe: a .lnk whose target is an app execution alias in %LOCALAPPDATA%\Microsoft\WindowsApps.
internal static class ShortcutMaker
{
    public static string Create(string aliasExe, string lnkPath)
    {
        if (aliasExe != Path.GetFileName(aliasExe))
        {
            throw new ArgumentException("aliasExe must be a bare file name such as notepad.exe", nameof(aliasExe));
        }

        string target = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", aliasExe);

        string fullLnk = Path.GetFullPath(lnkPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullLnk)!);

        IShellLinkW link = (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(ShellGuids.ShellLinkClsid, true)!)!;
        link.SetPath(target);
        link.SetDescription("GridProbe R3: link to an execution alias");
        ((IPersistFile)link).Save(fullLnk, true);
        Marshal.ReleaseComObject(link);

        return target;
    }
}
