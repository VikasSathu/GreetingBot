using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public sealed class DesktopApp
{
    public string Name;
    public string Executable;
    public string ProcessName;
}

public sealed class DesktopApps
{
    private readonly Dictionary<string, DesktopApp> apps =
        new Dictionary<string, DesktopApp>(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<DesktopApp> All { get { return apps.Values.OrderBy(a => a.Name); } }
    public DesktopApps(string folder)
    {
        string file = Path.Combine(folder, "apps.ini");
        if (!File.Exists(file)) return;
        foreach (string line in File.ReadAllLines(file))
        {
            string value = line.Trim();
            if (value.Length == 0 || value.StartsWith("#")) continue;
            int equals = value.IndexOf('=');
            if (equals < 1) continue;
            string name = value.Substring(0, equals).Trim().ToLowerInvariant();
            string[] parts = value.Substring(equals + 1).Split('|');
            if (parts.Length != 2 || !Regex.IsMatch(name, @"^[a-z][a-z ]{0,31}$")) continue;
            string exe = Environment.ExpandEnvironmentVariables(parts[0].Trim());
            string process = parts[1].Trim();
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(process, @"^[a-zA-Z0-9_.-]+$")) continue;
            if (!Path.IsPathRooted(exe) && (exe.Contains("\\") || exe.Contains("/")))
                exe = Path.GetFullPath(Path.Combine(folder, exe));
            apps[name] = new DesktopApp { Name = name, Executable = exe, ProcessName = process };
        }
    }
    public string Open(DesktopApp app)
    {
        try
        {
            Process process = Process.Start(new ProcessStartInfo {
                FileName = app.Executable, UseShellExecute = true
            });
            if (process != null) process.Dispose();
            return "Opening " + app.Name + ".";
        }
        catch (Exception) { return "I couldn't open " + app.Name + ". Check its path in apps.ini."; }
    }
    public string Close(DesktopApp app)
    {
        int requested = 0;
        int session = Process.GetCurrentProcess().SessionId;
        foreach (Process process in Process.GetProcessesByName(app.ProcessName))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId == session && process.Id != Process.GetCurrentProcess().Id &&
                        process.MainWindowHandle != IntPtr.Zero && process.CloseMainWindow()) requested++;
                }
                catch (Exception) { }
            }
        }
        return requested > 0 ? "I asked " + app.Name + " to close." :
            "I couldn't find an open " + app.Name + " window to close.";
    }
}
