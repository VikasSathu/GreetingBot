using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Speech.Synthesis;
using System.Speech.Recognition;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

public sealed class AssistantSettings
{
    public string AssistantName = "Friday";
    public string OwnerName = "Vikas";
    public bool ShowWaves = true;
    public static AssistantSettings Load(string folder)
    {
        AssistantSettings settings = new AssistantSettings();
        string file = Path.Combine(folder, "properties.ini");
        if (File.Exists(file))
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#")) continue;
                int equals = trimmed.IndexOf('=');
                if (equals < 1) continue;
                string key = trimmed.Substring(0, equals).Trim();
                string value = trimmed.Substring(equals + 1).Trim();
                if (key.Equals("assistant_name", StringComparison.OrdinalIgnoreCase) &&
                    Regex.IsMatch(value, @"^[\p{L}][\p{L} ]{0,23}$"))
                    settings.AssistantName = value;
                if (key.Equals("owner_name", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
                    settings.OwnerName = value;
                bool enabled;
                if (key.Equals("show_waves", StringComparison.OrdinalIgnoreCase) && Boolean.TryParse(value, out enabled))
                    settings.ShowWaves = enabled;
            }
        }
        return settings;
    }
}

public sealed class AssistantCommands
{
    private readonly Dictionary<string, Action> handlers =
        new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
    public static string Normalize(string text)
    {
        return Regex.Replace((text ?? "").ToLowerInvariant(), @"[^\p{L}\p{N} ]", "")
            .Trim().Replace("im back", "i am back").Replace("hey hey ", "hey ");
    }
    public void Add(string name, Action handler) { handlers[Normalize(name)] = handler; }
    public bool Run(string name)
    {
        Action handler;
        if (!handlers.TryGetValue(Normalize(name), out handler)) return false;
        handler();
        return true;
    }
}

public sealed class FridayContext : ApplicationContext
{
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly Control dispatcher = new Control();
    private readonly AssistantCommands commands = new AssistantCommands();
    private SpeechSynthesizer speech;
    private SpeechRecognitionEngine listener;
    private ToolStripMenuItem listenItem;
    private DateTime lastGreeting = DateTime.MinValue;
    private bool muted;
    private readonly string folder = AppDomain.CurrentDomain.BaseDirectory;
    private readonly string name;
    private readonly string assistant;
    private Icon trayIcon;
    private ToolStripLabel statusLabel;
    private WaveDisplay waves;
    private ToolStripMenuItem wavesItem;
    private ToolStripMenuItem startupItem;
    private readonly InputWaveHistory inputHistory = new InputWaveHistory();
    private DesktopApps desktopApps;
    private DateTime wakeUntil = DateTime.MinValue;
    private string Wake { get { return "hey " + assistant.ToLowerInvariant(); } }

    public FridayContext()
    {
        IntPtr handle = dispatcher.Handle;
        AssistantSettings settings = AssistantSettings.Load(folder);
        name = settings.OwnerName;
        assistant = settings.AssistantName;
        desktopApps = new DesktopApps(folder);
        try
        {
            speech = new SpeechSynthesizer();
            string voiceFile = Path.Combine(folder, "voice.txt");
            if (File.Exists(voiceFile))
                try { speech.SelectVoice(File.ReadAllText(voiceFile).Trim()); } catch { }
            speech.Rate = 0;
        }
        catch (Exception ex) { Log(ex.Message); }

        // Register new commands here. Add a spoken phrase to StartListening as well.
        commands.Add(Wake, ArmCommandListening);
        commands.Add(Wake + " i am back", Greet);
        commands.Add(Wake + " what time is it", delegate { Say("The time is " + DateTime.Now.ToString("h:mm tt") + "."); });
        commands.Add(Wake + " system status", delegate { Say("Your session is active."); });
        commands.Add(Wake + " what is the date", delegate { Say("Today is " + DateTime.Now.ToString("dddd, MMMM d") + "."); });
        commands.Add(Wake + " what can you do", AnnounceApps);
        foreach (DesktopApp app in desktopApps.All)
        {
            commands.Add("open " + app.Name, delegate { RunApp(app, true); });
            commands.Add("close " + app.Name, delegate { RunApp(app, false); });
            commands.Add(Wake + " open " + app.Name, delegate { RunApp(app, true); });
            commands.Add(Wake + " close " + app.Name, delegate { RunApp(app, false); });
        }
        commands.Add("help", delegate { MessageBox.Show("Say " + Wake + ", then open or close an app.\nApps: " +
            String.Join(", ", desktopApps.All.Select(a => a.Name).ToArray()) +
            "\nAlso try: " + Wake + " I'm back, or " + Wake + " what time is it.", assistant + " commands"); });
        commands.Add("exit", delegate { ExitThread(); });

        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Renderer = new AssistantMenuRenderer();
        menu.Font = new Font("Segoe UI", 10);
        menu.Padding = new Padding(6);
        ToolStripLabel heading = new ToolStripLabel(assistant.ToUpperInvariant());
        heading.Tag = "accent";
        heading.Font = new Font("Segoe UI Semibold", 13, FontStyle.Bold);
        menu.Items.Add(heading);
        statusLabel = new ToolStripLabel("Voice listening off");
        statusLabel.Tag = "status";
        menu.Items.Add(statusLabel);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Say hello", null, delegate { Greet(); });
        menu.Items.Add("Enter a command", null, delegate { ShowCommands(); });
        listenItem = new ToolStripMenuItem("Listen for Hey " + assistant);
        listenItem.Click += delegate { if (listener == null) StartListening(); else StopListening(); };
        menu.Items.Add(listenItem);
        ToolStripMenuItem voices = new ToolStripMenuItem("Choose voice");
        if (speech != null)
        {
            foreach (InstalledVoice voice in speech.GetInstalledVoices())
            {
                if (!voice.Enabled) continue;
                string voiceName = voice.VoiceInfo.Name;
                ToolStripMenuItem item = new ToolStripMenuItem(voiceName);
                item.Checked = speech.Voice.Name == voiceName;
                item.Click += delegate {
                    try
                    {
                        speech.SelectVoice(voiceName);
                        foreach (ToolStripMenuItem other in voices.DropDownItems) other.Checked = false;
                        item.Checked = true;
                        try { File.WriteAllText(Path.Combine(folder, "voice.txt"), voiceName); } catch (Exception ex) { Log(ex.Message); }
                        Say("Voice selected. " + assistant + " online.");
                    }
                    catch (Exception ex) { MessageBox.Show(ex.Message, "Friday"); }
                };
                voices.DropDownItems.Add(item);
            }
        }
        voices.Enabled = voices.DropDownItems.Count > 0;
        menu.Items.Add(voices);
        ToolStripMenuItem mute = new ToolStripMenuItem("Mute voice");
        mute.Click += delegate { muted = !muted; mute.Checked = muted; if (muted && speech != null) speech.SpeakAsyncCancelAll(); };
        menu.Items.Add(mute);
        wavesItem = new ToolStripMenuItem("Show wave display");
        wavesItem.Checked = settings.ShowWaves;
        wavesItem.Click += delegate {
            if (waves != null) { waves.Close(); waves.Dispose(); waves = null; }
            else ShowWaves();
            wavesItem.Checked = waves != null;
            SaveWaveSetting(wavesItem.Checked);
        };
        menu.Items.Add(wavesItem);
        startupItem = new ToolStripMenuItem("Start at Windows sign-in");
        startupItem.Click += delegate {
            try
            {
                bool enable = !StartupShortcut.Enabled();
                StartupShortcut.Set(enable);
                startupItem.Checked = enable;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, assistant); }
        };
        menu.Items.Add(startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { ExitThread(); });
        menu.Opening += delegate {
            statusLabel.Text = (listener == null ? "Voice listening off" : "Voice listening on") +
                (muted ? "  ·  Muted" : "");
        };
        string customIcon = Path.Combine(folder, "tray.ico");
        if (File.Exists(customIcon))
        {
            try { using (Icon icon = new Icon(customIcon)) trayIcon = (Icon)icon.Clone(); }
            catch (Exception ex) { Log(ex.Message); }
        }
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AssistantIcon.ico"))
        {
            if (trayIcon == null && stream != null) using (Icon icon = new Icon(stream)) trayIcon = (Icon)icon.Clone();
        }
        tray.Icon = trayIcon ?? SystemIcons.Application;
        tray.Text = assistant;
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.DoubleClick += delegate { ShowCommands(); };
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerMode;
        if (settings.ShowWaves) ShowWaves();
        Welcome();
    }

    private void ShowWaves()
    {
        waves = new WaveDisplay(assistant, GetWaveState, inputHistory.GetLevels);
        waves.Show();
    }
    private string GetWaveState()
    {
        if (!muted && speech != null && speech.State == SynthesizerState.Speaking) return "Speaking";
        if (listener != null && DateTime.UtcNow < wakeUntil) return "Ready";
        return listener != null ? "Listening" : "Standby";
    }
    private void ArmCommandListening()
    {
        if (listener == null) { Say("Voice listening is off. Enable it from the tray menu."); return; }
        wakeUntil = DateTime.UtcNow.AddSeconds(15);
        Say("Yes, " + name + "? I'm listening.");
    }
    private void AnnounceApps()
    {
        Say("I can open or close " + String.Join(", ", desktopApps.All.Select(a => a.Name).ToArray()) + ".");
    }
    private void RunApp(DesktopApp app, bool open)
    {
        wakeUntil = DateTime.MinValue;
        Say(open ? desktopApps.Open(app) : desktopApps.Close(app));
    }
    private void SaveWaveSetting(bool enabled)
    {
        try
        {
            string file = Path.Combine(folder, "properties.ini");
            List<string> lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            lines.RemoveAll(line => line.TrimStart().StartsWith("show_waves=", StringComparison.OrdinalIgnoreCase));
            lines.Add("show_waves=" + enabled.ToString().ToLowerInvariant());
            File.WriteAllLines(file, lines.ToArray());
        }
        catch (Exception ex) { Log(ex.Message); }
    }

    private void Log(string message)
    {
        try { File.AppendAllText(Path.Combine(folder, "assistant.log"), DateTime.Now + " " + message + Environment.NewLine); } catch { }
    }
    private void Say(string message)
    {
        Log(message);
        if (!muted && speech != null)
        {
            try { speech.SpeakAsyncCancelAll(); speech.SpeakAsync(message); return; }
            catch (Exception ex) { Log(ex.Message); }
        }
        tray.ShowBalloonTip(3000, assistant, message, ToolTipIcon.Info);
    }
    private void Greet()
    {
        Say("Welcome back, " + name + ". " + assistant + " at your service. What shall we work on today?");
    }
    private void Welcome()
    {
        if ((DateTime.Now - lastGreeting).TotalSeconds < 20) return;
        lastGreeting = DateTime.Now;
        int hour = DateTime.Now.Hour;
        string greeting = hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        Say(greeting + ", " + name + ". " + assistant + " online.");
    }
    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    { if (e.Reason == SessionSwitchReason.SessionUnlock) Dispatch(Welcome); }
    private void OnPowerMode(object sender, PowerModeChangedEventArgs e)
    { if (e.Mode == PowerModes.Resume) Dispatch(Welcome); }
    private void Dispatch(Action action)
    {
        try { if (!dispatcher.IsDisposed) dispatcher.BeginInvoke((MethodInvoker)delegate { action(); }); }
        catch (InvalidOperationException) { }
    }
    private void StartListening()
    {
        try
        {
            RecognizerInfo info = SpeechRecognitionEngine.InstalledRecognizers()
                .OrderByDescending(r => r.Culture.TwoLetterISOLanguageName == "en").FirstOrDefault();
            if (info == null) throw new Exception("No Windows speech recognizer is installed.");
            listener = new SpeechRecognitionEngine(info);
            List<string> spoken = new List<string> { Wake, Wake + " i am back", Wake + " I'm back",
                "hey " + Wake + " i am back", "hey " + Wake + " I'm back",
                Wake + " what time is it", Wake + " system status", Wake + " what is the date",
                Wake + " what can you do" };
            foreach (DesktopApp app in desktopApps.All)
            {
                spoken.Add("open " + app.Name);
                spoken.Add("close " + app.Name);
                spoken.Add(Wake + " open " + app.Name);
                spoken.Add(Wake + " close " + app.Name);
            }
            Choices phrases = new Choices(spoken.ToArray());
            GrammarBuilder builder = new GrammarBuilder();
            builder.Culture = info.Culture;
            builder.Append(phrases);
            listener.LoadGrammar(new Grammar(builder));
            listener.SetInputToDefaultAudioDevice();
            listener.SpeechRecognized += OnRecognized;
            listener.AudioLevelUpdated += OnAudioLevel;
            listener.RecognizeAsync(RecognizeMode.Multiple);
            listenItem.Checked = true;
            Say("Voice listening enabled.");
        }
        catch (Exception ex)
        {
            if (listener != null) { listener.Dispose(); listener = null; }
            listenItem.Checked = false;
            MessageBox.Show("Could not start voice recognition. " + ex.Message, assistant);
        }
    }
    private void OnRecognized(object sender, SpeechRecognizedEventArgs e)
    {
        if (e.Result.Confidence < 0.65f) return;
        string phrase = e.Result.Text;
        Dispatch(delegate {
            if (listener == null || (speech != null && speech.State == SynthesizerState.Speaking)) return;
            string normalized = AssistantCommands.Normalize(phrase);
            if ((normalized.StartsWith("open ") || normalized.StartsWith("close ")) &&
                DateTime.UtcNow >= wakeUntil) return;
            commands.Run(phrase);
        });
    }
    private void OnAudioLevel(object sender, AudioLevelUpdatedEventArgs e)
    { inputHistory.Add(e.AudioLevel); }
    private void StopListening()
    {
        if (listener == null) return;
        SpeechRecognitionEngine old = listener;
        listener = null;
        old.SpeechRecognized -= OnRecognized;
        old.AudioLevelUpdated -= OnAudioLevel;
        wakeUntil = DateTime.MinValue;
        inputHistory.Clear();
        old.RecognizeAsyncCancel();
        old.Dispose();
        listenItem.Checked = false;
    }
    private void ShowCommands()
    {
        using (Form form = new Form())
        using (TextBox input = new TextBox())
        using (Button button = new Button())
        {
            form.Text = assistant;
            form.ClientSize = new Size(440, 145);
            form.BackColor = Color.FromArgb(17, 25, 43);
            form.ForeColor = Color.FromArgb(229, 238, 250);
            form.Font = new Font("Segoe UI", 10);
            form.StartPosition = FormStartPosition.CenterScreen;
            Label prompt = new Label();
            prompt.Text = "Enter a command, or type help";
            prompt.SetBounds(18, 12, 395, 24);
            form.Controls.Add(prompt);
            input.SetBounds(18, 40, 404, 28);
            input.BackColor = Color.FromArgb(31, 45, 66);
            input.ForeColor = Color.White;
            input.BorderStyle = BorderStyle.FixedSingle;
            button.Text = "Run command";
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Color.FromArgb(43, 82, 110);
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = Color.FromArgb(91, 220, 255);
            button.SetBounds(280, 86, 142, 35);
            form.Controls.Add(input); form.Controls.Add(button);
            form.AcceptButton = button;
            button.Click += delegate { form.DialogResult = DialogResult.OK; };
            if (form.ShowDialog() == DialogResult.OK && !commands.Run(input.Text))
                MessageBox.Show("Unknown command. Type help for examples.", assistant);
        }
    }
    protected override void ExitThreadCore()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerMode;
        StopListening();
        if (waves != null) { waves.Close(); waves.Dispose(); waves = null; }
        tray.Visible = false;
        tray.Dispose();
        if (trayIcon != null) trayIcon.Dispose();
        if (speech != null) speech.Dispose();
        dispatcher.Dispose();
        base.ExitThreadCore();
    }
}

public static class Program
{
    [STAThread]
    public static void Main()
    {
        bool created;
        using (Mutex instance = new Mutex(true, "Local\\FridayGreetingAssistant", out created))
        {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FridayContext());
        }
    }
}

