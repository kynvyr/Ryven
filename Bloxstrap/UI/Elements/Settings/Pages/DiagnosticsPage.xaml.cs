using System.Windows;

namespace Bloxstrap.UI.Elements.Settings.Pages;

public partial class DiagnosticsPage
{
    public DiagnosticsPage() => InitializeComponent();

    private static string Check<T>(string file) where T : class
    {
        if (!File.Exists(file))
            return "No saved file yet";
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file)) == null ? "Empty" : "Readable";
        }
        catch (JsonException) { return "Invalid JSON · check backups"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return "Cannot read file"; }
    }

    private void Refresh(object sender, RoutedEventArgs e)
    {
        var config = App.Settings.Prop;
        int broken = config.Games.Count(g => GameProfiles.Resolve(config, g.PlaceId.ToString()) == null);
        string player = File.Exists(new AppData.RobloxPlayerData().ExecutablePath) ? "Executable found" : "Missing · install or repair";
        string space;
        try { space = $"{new DriveInfo(Path.GetPathRoot(Paths.Base)!).AvailableFreeSpace / 1073741824d:N1} GB free"; }
        catch (Exception) { space = "Unavailable"; }
        Results.Text = String.Join(Environment.NewLine, new[] {
            $"Roblox Player    ·    {player}",
            $"Ryven settings    ·    {Check<Models.Persistable.Settings>(App.Settings.FileLocation)}",
            $"Client settings    ·    {Check<Dictionary<string, object>>(App.FastFlags.FileLocation)}",
            $"Game shortcuts    ·    {config.Games.Count} linked, {broken} missing presets",
            $"Storage    ·    {space}",
            $"Runtime    ·    .NET {Environment.Version}   /   Ryven {App.Version}"
        });
        var state = App.PlayerState.Prop;
        Rollback.IsEnabled = state.CanRestore(state.PreviousPlayerVersion);
        Versions.Text = "Installed   ·   " + (String.IsNullOrEmpty(state.VersionGuid) ? "No Player found" : state.VersionGuid)
            + Environment.NewLine + (Rollback.IsEnabled ? $"Previous   ·   {state.PreviousPlayerVersion}"
                : state.UsingPreviousPlayer ? "Use Repair player to return to the latest release."
                : "Previous build history starts with your next Player update.");
        Timestamp.Text = $"Local checks completed at {DateTime.Now:t}";
    }

    private void Open(string path)
    {
        if (Directory.Exists(path))
            Utilities.ShellExecute(path);
        else
            Status.Text = "This folder has not been created yet.";
    }

    private void Logs(object sender, RoutedEventArgs e) => Open(Paths.Logs);
    private void Backups(object sender, RoutedEventArgs e) => Open(Path.Combine(Paths.Base, "Backups"));

    private async void Repair(object sender, RoutedEventArgs e)
    {
        if (Process.GetProcessesByName("RobloxPlayerBeta").Length > 0)
        {
            Status.Text = "Close Roblox Player before changing the installed build.";
            return;
        }
        bool previous = sender == Rollback;
        var state = App.PlayerState.Prop;
        string? target = state.PreviousPlayerVersion;
        if (previous && !state.CanRestore(target))
            return;
        string prompt = previous
            ? $"Download and launch {target} from Roblox? This replaces the installed Player. Older builds may have missing fixes or be blocked. Use Repair player to return to the latest version."
            : "Download and reinstall Roblox Player now?";
        if (Frontend.ShowMessageBox(prompt, MessageBoxImage.Question,
            MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;

        RepairButton.IsEnabled = Rollback.IsEnabled = false;
        try
        {
            string arguments = previous ? $"-player -force -previousplayer {target}" : "-player -force -nolaunch";
            using var process = Process.Start(Paths.Process, arguments);
            if (process == null)
                throw new InvalidOperationException("Could not start repair.");
            Status.Text = previous ? "Checking the previous build with Roblox…" : "Repair is running. Follow progress in the bootstrapper window.";
            await process.WaitForExitAsync();
            App.PlayerState.Load(false);
            Status.Text = previous ? (process.ExitCode == 0 && App.PlayerState.Prop.VersionGuid == target
                ? "Previous build installed. Roblox may still require an update."
                : "The previous build could not be started. Check the logs or repair Player.") : process.ExitCode == 0 ? "Repair process ended. Review the checks above." : "Repair stopped. Check the latest log.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { RepairButton.IsEnabled = true; Refresh(sender, e); }
    }
}
