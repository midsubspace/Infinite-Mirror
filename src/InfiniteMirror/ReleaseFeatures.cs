using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace InfiniteMirror;
public partial class MainWindow
{
    private static readonly Version InstalledRelease = new(0,1,1,5);
    private static readonly HttpClient ReleaseHttp = new() { Timeout = TimeSpan.FromMinutes(10) };
    private bool checkingRelease;
    private sealed record ReleasePreferences(bool AutoCheck = true, bool ShowNotes = true, string Seen = "");
    private ReleasePreferences releasePrefs = new();
    private string ReleasePrefsPath => Path.Combine(appData, "release-preferences.json");
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    private void InitializeReleaseFeatures()
    {
        try { int dark = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int)); } catch { }
        try { if (File.Exists(ReleasePrefsPath)) releasePrefs = JsonSerializer.Deserialize<ReleasePreferences>(File.ReadAllText(ReleasePrefsPath)) ?? new(); } catch { }
        if (releasePrefs.ShowNotes && releasePrefs.Seen != "0.1.1.5") ShowReleaseNotes();
        if (releasePrefs.AutoCheck) _ = CheckReleaseAsync(false);
    }
    private void SaveReleasePrefs() { try { Directory.CreateDirectory(appData); File.WriteAllText(ReleasePrefsPath, JsonSerializer.Serialize(releasePrefs)); } catch (Exception ex) { AddLog(ex.Message); } }
    private void WhatsNew_Click(object sender, RoutedEventArgs e) => ShowReleaseNotes();
    private void ShowReleaseNotes()
    {
        var panel = new DockPanel { Margin = new Thickness(20) };
        var options = new StackPanel(); DockPanel.SetDock(options, Dock.Bottom); panel.Children.Add(options);
        var auto = new CheckBox { Content = "Check for updates at startup", IsChecked = releasePrefs.AutoCheck };
        var notes = new CheckBox { Content = "Show release notes after upgrades", IsChecked = releasePrefs.ShowNotes };
        options.Children.Add(auto); options.Children.Add(notes);
        var text = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = new SolidColorBrush(Color.FromRgb(11,12,25)), Foreground = Brushes.White, BorderThickness = new Thickness(0), Text = ReadReleaseNotes() };
        panel.Children.Add(text);
        var dialog = new Window { Owner = this, Title = "What's new · Infinite Mirror", Width = 620, Height = 500, Background = new SolidColorBrush(Color.FromRgb(23,24,46)), Content = panel, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        dialog.ShowDialog(); releasePrefs = new(auto.IsChecked == true, notes.IsChecked == true, "0.1.1.5"); SaveReleasePrefs();
    }
    private static string ReadReleaseNotes()
    {
        try { return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CHANGELOG.md")); }
        catch (IOException) { return "Release notes unavailable."; }
        catch (UnauthorizedAccessException) { return "Release notes unavailable."; }
    }
    private async void Updates_Click(object sender, RoutedEventArgs e) => await CheckReleaseAsync(true);
    private async Task CheckReleaseAsync(bool manual)
    {
        if (checkingRelease) return; checkingRelease = true;
        string? temp = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/midsubspace/Infinite-Mirror/releases/latest");
            request.Headers.UserAgent.ParseAdd("InfiniteMirror/0.1.1.5");
            using var response = await ReleaseHttp.SendAsync(request); response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); var root = doc.RootElement;
            if (closing) return;
            if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return;
            if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var latest)) throw new InvalidDataException("Unknown release version.");
            if (latest <= InstalledRelease) { if (manual) MessageBox.Show(this,"You are up to date.","Infinite Mirror"); return; }
            string Asset(string name) { foreach (var asset in root.GetProperty("assets").EnumerateArray()) if (asset.GetProperty("name").GetString() == name) { var url = asset.GetProperty("browser_download_url").GetString()!; if (!url.StartsWith("https://github.com/midsubspace/Infinite-Mirror/releases/download/",StringComparison.Ordinal)) throw new InvalidDataException("Unexpected asset URL."); return url; } throw new InvalidDataException("Missing release asset: " + name); }
            const string filename = "Infinite-Mirror-Setup-x64.exe";
            if (MessageBox.Show(this,$"Version {latest} is available.\n\n{root.GetProperty("body").GetString()}\n\nDownload installer?","Infinite Mirror update",MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var sums = await ReleaseHttp.GetStringAsync(Asset("SHA256SUMS.txt"));
            var expected = sums.Split('\n').Select(x=>x.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries)).FirstOrDefault(x=>x.Length==2 && x[1]==filename)?[0];
            if (expected == null || expected.Length != 64 || !expected.All(Uri.IsHexDigit)) throw new InvalidDataException("Missing or invalid installer checksum.");
            temp = Path.Combine(Path.GetTempPath(),"InfiniteMirror-"+Guid.NewGuid().ToString("N")+".exe");
            using (var stream = await ReleaseHttp.GetStreamAsync(Asset(filename))) using (var file = new FileStream(temp,FileMode.CreateNew)) await stream.CopyToAsync(file);
            using (var file = File.OpenRead(temp)) { var hash = Convert.ToHexString(await SHA256.HashDataAsync(file)); if (!hash.Equals(expected,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Installer checksum mismatch."); }
            if (closing) return;
            if (MessageBox.Show(this,"Checksum verified. This does not establish publisher trust. Launch installer and close Infinite Mirror?","Install update",MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            if (!StopReceiver()) return;
            SaveSettings(); Process.Start(new ProcessStartInfo(temp) { UseShellExecute = true }); temp = null; Close();
        }
        catch (Exception ex) { if (closing) return; if (manual) MessageBox.Show(this,ex.Message,"Update check failed"); else AddLog("Update check failed: " + ex.Message); }
        finally { checkingRelease = false; if (temp != null) try { File.Delete(temp); } catch { } }
    }
}
