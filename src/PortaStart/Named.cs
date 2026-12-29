using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace PortaStart;

/// <summary>
/// Named locks that this user can open whether or not the copy that made them runs as administrator (winget installs
/// for all users are often run from an administrator terminal). With default rights the other copy gets "access denied".
/// </summary>
internal static class Named
{
    public static Mutex Mutex(string name, bool own, out bool created)
    {
        var rights = new MutexSecurity();
        rights.AddAccessRule(new MutexAccessRule(WindowsIdentity.GetCurrent().User, MutexRights.FullControl, AccessControlType.Allow));
        return new Mutex(own, name, out created, rights);
    }

    public static EventWaitHandle Event(string name)
    {
        var rights = new EventWaitHandleSecurity();
        rights.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return new EventWaitHandle(false, EventResetMode.ManualReset, name, out _, rights);
    }

    /// <summary>True when it exists, also when it belongs to a copy that won't let this one open it.</summary>
    public static bool Exists(string name)
    {
        try { using var m = System.Threading.Mutex.OpenExisting(name, MutexRights.Synchronize); return true; }
        catch (UnauthorizedAccessException) { return true; }
        catch { return false; }
    }
}

/// <summary>Small files that the watcher and a command run by hand may touch at the same moment.</summary>
internal static class SafeFile
{
    public static string[] ReadLines(string path) => Retry(() => File.Exists(path) ? File.ReadAllLines(path) : new string[0]);

    /// <summary>Writes a new file and swaps it in, so a crash or a full disk never leaves half a file.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
        Retry(() =>
        {
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            return 0;
        });
    }

    private static T Retry<T>(Func<T> f)
    {
        for (int i = 0; ; i++)
        {
            try { return f(); }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && i < 20) { Thread.Sleep(50); }
        }
    }
}
