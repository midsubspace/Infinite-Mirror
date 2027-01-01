using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace InfiniteMirror;

public partial class MainWindow : Window
{
    private Process? receiver;
    private readonly Queue<string> logs = new();
    private readonly string appData = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InfiniteMirror");
    private readonly Mutex singleInstance = new(false, @"Local\InfiniteMirror.Receiver");
    private bool ownsMutex;
    private bool closing;
    private string pin = "";
    private readonly DispatcherTimer poll;

    private sealed record Settings(string Name, bool Audio, bool Software, int RendererIndex);

    public MainWindow()
    {
        InitializeComponent();
        poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        poll.Tick += (_, _) => PollReceiver();
        Loaded += (_, _) =>
        {
            try { ownsMutex = singleInstance.WaitOne(0); }
            catch (AbandonedMutexException) { ownsMutex = true; }
            if (!ownsMutex)
            {
                MessageBox.Show("Infinite Mirror is already open.", "Infinite Mirror");
                Close();
                return;
            }
            LoadSettings();
            AddLog("Start the receiver when you are ready to mirror.");
            poll.Start();
            InitializeReleaseFeatures();
        };
        Closing += (_, e) =>
        {
            if (!StopReceiver())
            {
                e.Cancel = true;
                return;
            }
            closing = true;
            poll.Stop();
            if (ownsMutex) SaveSettings();
            if (ownsMutex) singleInstance.ReleaseMutex();
            singleInstance.Dispose();
        };
    }

    private void LoadSettings()
    {
        try
        {
            var path = Path.Combine(appData, "settings.json");
            if (!File.Exists(path)) return;
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path));
            if (settings == null) return;
            if (ValidName(settings.Name)) DeviceName.Text = settings.Name;
            AudioEnabled.IsChecked = settings.Audio;
            SoftwareDecode.IsChecked = settings.Software;
            Renderer.SelectedIndex = Math.Clamp(settings.RendererIndex, 0, 1);
        }
        catch (Exception ex) { AddLog("Settings not loaded: " + ex.Message); }
    }

    private void SaveSettings()
    {
        // Never store pairing PINs or receiver logs on disk.
        try
        {
            Directory.CreateDirectory(appData);
            var name = DeviceName.Text.Trim();
            if (!ValidName(name)) name = "Infinite Mirror";
            var settings = new Settings(name, AudioEnabled.IsChecked == true,
                SoftwareDecode.IsChecked == true, Renderer.SelectedIndex);
            var path = Path.Combine(appData, "settings.json");
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(settings));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception ex) { AddLog("Settings could not be saved: " + ex.Message); }
    }

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= 48 } && name[0] != '-' &&
        name.All(c => c is >= ' ' and <= '~') && !name.Contains('"');

    private void SetState(string state, string detail, string color)
    {
        StatusText.Text = state;
        StatusDetail.Text = detail;
        StatusDot.Fill = (Brush)new BrushConverter().ConvertFromString(color)!;
    }

    private void SetControls(bool active)
    {
        StartButton.IsEnabled = !active;
        StopButton.IsEnabled = active;
        DeviceName.IsEnabled = !active;
        AudioEnabled.IsEnabled = !active;
        SoftwareDecode.IsEnabled = !active;
        Renderer.IsEnabled = !active;
        PinText.Text = active ? pin : "— — — —";
    }

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        if (receiver != null) return;
        var name = DeviceName.Text.Trim();
        if (!ValidName(name))
        {
            MessageBox.Show("Choose a name with 1–48 printable ASCII characters. Do not begin with a hyphen or use quotes.", "Invalid device name");
            return;
        }

        var runtime = Path.Combine(AppContext.BaseDirectory, "receiver");
        var bin = Path.Combine(runtime, "bin");
        var exe = Path.Combine(bin, "uxplay.exe");
        var plugins = Path.Combine(runtime, "lib", "gstreamer-1.0");
        var scanner = Path.Combine(runtime, "libexec", "gstreamer-1.0", "gst-plugin-scanner.exe");
        if (!File.Exists(exe) || !Directory.Exists(plugins) || !File.Exists(scanner))
        {
            SetState("Receiver unavailable", "Reinstall Infinite Mirror using the official installer.", "#F5A677");
            AddLog("Receiver or GStreamer plugins missing: " + runtime);
            return;
        }

        Process? process = null;
        try
        {
            Directory.CreateDirectory(appData);
            // Use our own empty config, rather than picking up a user's unrelated UxPlay settings.
            var config = Path.Combine(appData, "receiver.rc");
            File.WriteAllText(config, "# Infinite Mirror managed receiver configuration\n", new UTF8Encoding(false));
            pin = RandomNumberGenerator.GetInt32(1000, 10000).ToString();
            var info = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = bin,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            var renderer = (Renderer.SelectedItem as ComboBoxItem)?.Tag as string ?? "d3d11videosink";
            foreach (var arg in new[] { "-rc", config, "-n", name, "-nh", "-pin", pin, "-vs", renderer })
                info.ArgumentList.Add(arg);
            if (AudioEnabled.IsChecked != true)
            {
                info.ArgumentList.Add("-as");
                info.ArgumentList.Add("0");
            }
            else
            {
                info.ArgumentList.Add("-as");
                info.ArgumentList.Add("autoaudiosink");
            }
            if (SoftwareDecode.IsChecked == true) info.ArgumentList.Add("-avdec");
            info.Environment["PATH"] = bin + ";" + (Environment.GetEnvironmentVariable("PATH") ?? "");
            info.Environment["GST_PLUGIN_SYSTEM_PATH_1_0"] = plugins;
            info.Environment["GST_PLUGIN_PATH_1_0"] = "";
            info.Environment["GST_PLUGIN_SYSTEM_PATH"] = plugins;
            info.Environment["GST_PLUGIN_PATH"] = "";
            info.Environment["GST_PLUGIN_SCANNER"] = scanner;
            info.Environment["GST_REGISTRY"] = Path.Combine(appData, "gst-registry.bin");
            info.Environment["GST_DEBUG_NO_COLOR"] = "1";

            process = new Process { StartInfo = info };
            process.OutputDataReceived += (_, args) => QueueLog(process, args.Data);
            process.ErrorDataReceived += (_, args) => QueueLog(process, args.Data);
            if (!process.Start()) throw new InvalidOperationException("Receiver did not start.");
            receiver = process;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            SetControls(true);
            SetState("Receiver starting", "Waiting for the AirPlay engine to initialize…", "#FFCF80");
            AddLog("Started local receiver for " + name + ". Use the pairing PIN shown above.");
            SaveSettings();
        }
        catch (Exception ex)
        {
            AddLog("Start failed: " + ex.Message);
            if (process != null)
            {
                try { if (!process.HasExited) process.Kill(true); } catch { }
                process.Dispose();
            }
            receiver = null;
            pin = "";
            SetControls(false);
            SetState("Start failed", "See the receiver log.", "#F5A677");
        }
    }

    private void QueueLog(Process origin, string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (closing || receiver != origin) return;
            AddLog(line);
            if (line.Contains("connection request from", StringComparison.OrdinalIgnoreCase))
                SetState("Connection requested", "Complete pairing on your iPhone if prompted.", "#44DBC4");
            else if (line.Contains("lost connection with client", StringComparison.OrdinalIgnoreCase))
                SetState("Connection interrupted", "The receiver is still running; reconnect from your iPhone.", "#FFCF80");
        }));
    }

    private void PollReceiver()
    {
        if (receiver == null) return;
        if (!receiver.HasExited)
        {
            if (StatusText.Text == "Receiver starting")
                SetState("Receiver running", "Check Screen Mirroring on your iPhone. Pairing is required for new clients.", "#44DBC4");
            return;
        }

        var previous = receiver;
        receiver = null;
        var code = previous.ExitCode;
        previous.Dispose();
        AddLog("Receiver exited (code " + code + ").");
        pin = "";
        SetControls(false);
        SetState("Receiver stopped", "If this was unexpected, check the log and restart.", code == 0 ? "#8393AA" : "#F5A677");
    }

    private bool StopReceiver()
    {
        if (receiver == null) return true;
        try
        {
            if (!receiver.HasExited)
            {
                receiver.Kill(entireProcessTree: true);
                if (!receiver.WaitForExit(3000))
                    throw new InvalidOperationException("The receiver has not exited yet.");
            }
            receiver.Dispose();
            receiver = null;
            pin = "";
            SetControls(false);
            SetState("Receiver stopped", "Start to make this PC discoverable.", "#8393AA");
            AddLog("Receiver stopped.");
            return true;
        }
        catch (Exception ex)
        {
            AddLog("Stop failed: " + ex.Message);
            SetState("Stop failed", "Try Stop again before closing the app.", "#F5A677");
            return false;
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => StopReceiver();

    private void AddLog(string line)
    {
        // Bound memory use and avoid writing pairing information to disk.
        if (line.Length > 4000) line = line[..4000] + "…";
        logs.Enqueue($"[{DateTime.Now:HH:mm:ss}] {line}");
        while (logs.Count > 200) logs.Dequeue();
        LogBox.Text = string.Join(Environment.NewLine, logs);
        LogBox.ScrollToEnd();
    }

    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Logs can contain device names, identifiers and pairing details. Copy them to the clipboard?", "Copy diagnostic log", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try { Clipboard.SetText(LogBox.Text); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Could not copy log"); }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        logs.Clear();
        LogBox.Clear();
    }
}

