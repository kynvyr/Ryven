using System.Windows;
using DiscordRPC;

namespace Bloxstrap.Integrations;

internal static class DiscordInvites
{
    internal const string ClientId = "1583432374295994378";
    internal const string Protocol = "discord-" + ClientId;
    private static int _opening;

    internal static bool Register(DiscordRpcClient client)
    {
        try
        {
            if (!client.RegisterUriScheme(executable: Paths.Application)) return false;
            // Discord supplies the secret over IPC. Never pass arbitrary URI arguments to Ryven.
            WindowsRegistry.RegisterProtocol(Protocol, "Ryven", Paths.Application, "-discordjoin");
            return true;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(nameof(DiscordInvites), $"Discord protocol unavailable ({ex.GetType().Name})");
            return false;
        }
    }

    internal static bool Open(string? secret)
    {
        if (PublicSession.Parse(secret) is not PublicSession session ||
            Interlocked.Exchange(ref _opening, 1) != 0) return false;
        try
        {
            if (App.LaunchSettings.QuietFlag.Active) return false;
            var answer = MessageBox.Show($"Open Roblox and join place {session.Place} from a Discord invite? This may leave your current game.",
                "Ryven — Join server", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return false;
            Process.Start(Paths.Application, "-player " + session.PlayerLink);
            return true;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(nameof(DiscordInvites), $"Could not open game ({ex.GetType().Name})");
            return false;
        }
        finally { Interlocked.Exchange(ref _opening, 0); }
    }

    // A cold launch has no watcher yet. Listen briefly for Discord's pending ACTIVITY_JOIN.
    internal static async Task ReceiveAsync()
    {
        try
        {
            using var client = new DiscordRpcClient(ClientId);
            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.OnJoin += (_, e) => pending.TrySetResult(e.Secret);
            if (!Register(client)) return;
            client.Initialize();
            client.Subscribe(EventType.Join);
            var secret = await pending.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Open(secret);
        }
        catch (TimeoutException)
        {
            Frontend.ShowMessageBox("Discord did not send the invite. Open Discord and try joining again.");
        }
        catch (Exception ex) { App.Logger.WriteException(nameof(DiscordInvites), ex); }
        finally { App.Terminate(); }
    }
}
