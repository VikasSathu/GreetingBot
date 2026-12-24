using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed class InputWaveHistory
{
    private struct Sample { public long Time; public float Level; }
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly List<Sample> samples = new List<Sample>();
    private readonly object gate = new object();
    public void Add(int level)
    {
        lock (gate)
        {
            long now = clock.ElapsedMilliseconds;
            samples.Add(new Sample { Time = now, Level = Math.Max(0, Math.Min(100, level)) });
            while (samples.Count > 0 && samples[0].Time < now - 1200) samples.RemoveAt(0);
        }
    }
    public void Clear() { lock (gate) samples.Clear(); }
    public float[] GetLevels()
    {
        float[] result = new float[180];
        lock (gate)
        {
            if (samples.Count == 0) return result;
            long now = clock.ElapsedMilliseconds;
            int j = 0;
            for (int i = 0; i < result.Length; i++)
            {
                double time = now - 1000 + 1000.0 * i / (result.Length - 1);
                while (j + 1 < samples.Count && samples[j + 1].Time <= time) j++;
                if (time < samples[j].Time) continue;
                float level = samples[j].Level;
                if (j + 1 < samples.Count && samples[j + 1].Time > samples[j].Time)
                {
                    double f = (time - samples[j].Time) / (samples[j + 1].Time - samples[j].Time);
                    level += (float)(Math.Min(1, f) * (samples[j + 1].Level - level));
                }
                else if (time - samples[j].Time > 150) level = 0;
                // Suppress low-level room noise and scale speech for display.
                result[i] = Math.Max(0, Math.Min(1, (level - 5) / 40f));
            }
        }
        return result;
    }
}

public sealed class WaveDisplay : Form
{
    private readonly Timer timer = new Timer();
    private readonly Func<string> getState;
    private readonly Func<float[]> getLevels;
    private double phase;
    private double energy = 0.12;
    private readonly string assistant;

    public WaveDisplay(string name, Func<string> state, Func<float[]> levels)
    {
        assistant = name; getState = state; getLevels = levels;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(310, 86);
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        DoubleBuffered = true;
        SetPosition();
        timer.Interval = 33;
        timer.Tick += delegate {
            string current = getState();
            double target = current == "Speaking" ? 0.85 : 0.12;
            energy += (target - energy) * 0.22;
            phase += current == "Speaking" ? 0.19 : 0.08;
            SetPosition();
            Invalidate();
        };
        timer.Start();
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            // Transparent to mouse input, non-activating, and absent from Alt+Tab.
            cp.ExStyle |= 0x20 | 0x08000000 | 0x80;
            return cp;
        }
    }
    private void SetPosition()
    {
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        Point target = new Point(area.Right - Width - 18, area.Bottom - Height - 18);
        if (Location != target) Location = target;
    }
    private GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right-d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath panel = Rounded(new Rectangle(1, 1, Width-3, Height-3), 18))
        using (SolidBrush bg = new SolidBrush(Color.FromArgb(15, 23, 40)))
        using (Pen border = new Pen(Color.FromArgb(48, 80, 110)))
        {
            g.FillPath(bg, panel);
            g.DrawPath(border, panel);
        }
        string state = getState();
        bool input = state == "Listening" || state == "Ready";
        float[] levels = input ? getLevels() : null;
        using (Font title = new Font("Segoe UI Semibold", 10, FontStyle.Bold))
        using (Font small = new Font("Segoe UI", 9))
        using (SolidBrush cyan = new SolidBrush(Color.FromArgb(100, 222, 255)))
        using (SolidBrush dim = new SolidBrush(Color.FromArgb(160, 181, 207)))
        {
            g.DrawString(assistant.ToUpperInvariant(), title, cyan, 15, 8);
            SizeF width = g.MeasureString(state, small);
            g.DrawString(state, small, dim, Width - width.Width - 15, 10);
        }
        for (int layer = 0; layer < 3; layer++)
        {
            PointF[] points = new PointF[180];
            for (int i = 0; i < points.Length; i++)
            {
                double t = i / (double)(points.Length-1);
                double envelope = Math.Pow(Math.Sin(Math.PI * t), 0.8);
                double wave = Math.Sin(t * Math.PI * (9 + layer * 2) + phase + layer * 1.8);
                wave += 0.28 * Math.Sin(t * Math.PI * 17 - phase * 0.7);
                double amplitude = 4 + 19 * energy;
                if (input)
                {
                    // The carrier is decorative. Its amplitude follows microphone levels.
                    envelope = Math.Min(1, Math.Min(t * 12, (1 - t) * 12));
                    amplitude = 0.8 + 22 * levels[i];
                    wave = Math.Sin(t * Math.PI * (28 + layer * 6) + layer * 1.7);
                }
                points[i] = new PointF((float)(16 + t * (Width-32)),
                    (float)(57 + wave * envelope * amplitude * (1 - layer * 0.13)));
            }
            Color color = layer == 0 ? Color.FromArgb(68, 210, 255) :
                layer == 1 ? Color.FromArgb(112, 145, 255) : Color.FromArgb(174, 106, 255);
            using (Pen glow = new Pen(Color.FromArgb(38, color), 5))
            using (Pen line = new Pen(color, 1.5f))
            {
                glow.LineJoin = LineJoin.Round; line.LineJoin = LineJoin.Round;
                g.DrawLines(glow, points); g.DrawLines(line, points);
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}

public static class StartupShortcut
{
    private static string ShortcutPath {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Desktop Assistant.lnk"); }
    }
    private static object Invoke(object obj, string member, BindingFlags flags, params object[] args)
    { return obj.GetType().InvokeMember(member, flags, null, obj, args); }
    private static object OpenShortcut(out object shell)
    {
        Type type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) throw new Exception("Windows shortcut support is unavailable.");
        shell = Activator.CreateInstance(type);
        return Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, ShortcutPath);
    }
    private static void Release(object obj)
    { if (obj != null && Marshal.IsComObject(obj)) Marshal.FinalReleaseComObject(obj); }
    public static bool Enabled()
    {
        if (!File.Exists(ShortcutPath)) return false;
        object shell = null, shortcut = null;
        try
        {
            shortcut = OpenShortcut(out shell);
            string target = Convert.ToString(Invoke(shortcut, "TargetPath", BindingFlags.GetProperty));
            return String.Equals(target, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        finally { Release(shortcut); Release(shell); }
    }
    public static void Set(bool enabled)
    {
        if (File.Exists(ShortcutPath) && !Enabled())
            throw new Exception("A different Desktop Assistant startup shortcut already exists. It was left unchanged.");
        if (!enabled) { if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath); return; }
        object shell = null, shortcut = null;
        try
        {
            shortcut = OpenShortcut(out shell);
            Invoke(shortcut, "TargetPath", BindingFlags.SetProperty, Application.ExecutablePath);
            Invoke(shortcut, "WorkingDirectory", BindingFlags.SetProperty, AppDomain.CurrentDomain.BaseDirectory);
            Invoke(shortcut, "Description", BindingFlags.SetProperty, "Desktop voice assistant");
            Invoke(shortcut, "Save", BindingFlags.InvokeMethod);
        }
        finally { Release(shortcut); Release(shell); }
    }
}
