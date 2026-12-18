using System.Windows;
using Bloxstrap.Models.RobloxApi;
using DiscordRPC;

namespace Bloxstrap.Integrations
{
    public class DiscordRichPresence : IDisposable
    {
        private readonly DiscordRpcClient _rpcClient = new(DiscordInvites.ClientId);
        private readonly ActivityWatcher _activityWatcher;
        private readonly Queue<Message> _messageQueue = new();

        private DiscordRPC.RichPresence? _currentPresence;
        private DiscordRPC.RichPresence? _originalPresence;

        private FixedSizeList<ThumbnailCacheEntry> _thumbnailCache = new FixedSizeList<ThumbnailCacheEntry>(20);

        private ulong? _smallImgBeingFetched = null;
        private ulong? _largeImgBeingFetched = null;
        private CancellationTokenSource? _fetchThumbnailsToken;

        private volatile bool _visible = true;
        private readonly object _gate = new();
        private CancellationTokenSource? _session;
        private bool _disposed;
        private int _prompting;
        private long _lastRequest;
        private readonly bool _native;

        public DiscordRichPresence(ActivityWatcher activityWatcher)
        {
            const string LOG_IDENT = "DiscordRichPresence";

            _activityWatcher = activityWatcher;

            _activityWatcher.OnGameJoin += (_, _) => ChangeGame();
            _activityWatcher.OnGameLeave += (_, _) => ChangeGame();
            _activityWatcher.OnRPCMessage += (_, message) =>
            {
                lock (_gate)
                    if (!_disposed) ProcessRPCMessage(message);
            };

            _rpcClient.OnReady += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"Received ready from user {e.User} ({e.User.ID})");

            _rpcClient.OnPresenceUpdate += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, "Presence updated");

            _rpcClient.OnError += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"An RPC error occurred - {e.Message}");

            _rpcClient.OnConnectionEstablished += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, "Established connection with Discord RPC");

            //spams log as it tries to connect every ~15 sec when discord is closed so not now
            //_rpcClient.OnConnectionFailed += (_, e) =>
            //    App.Logger.WriteLine(LOG_IDENT, "Failed to establish connection with Discord RPC");

            _rpcClient.OnClose += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"Lost connection to Discord RPC - {e.Reason} ({e.Code})");

            _native = DiscordInvites.Register(_rpcClient);
            _rpcClient.OnJoin += (_, e) => Task.Run(() => DiscordInvites.Open(e.Secret));
            _rpcClient.OnJoinRequested += (sender, e) => _ = AnswerAsync(e);
            _rpcClient.OnSubscribe += (_, e) => App.Logger.WriteLine(LOG_IDENT, $"Subscribed to {e.Event}");
            _rpcClient.Initialize();
            if (_native)
                _rpcClient.Subscribe(EventType.Join | EventType.JoinRequest);
        }

        public void ProcessRPCMessage(Message message, bool implicitUpdate = true)
        {
            const string LOG_IDENT = "DiscordRichPresence::ProcessRPCMessage";

            if (message.Command != "SetRichPresence" && message.Command != "SetLaunchData")
                return;

            if (_currentPresence is null || _originalPresence is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Presence is not set, enqueuing message");
                _messageQueue.Enqueue(message);
                return;
            }

            // a lot of repeated code here, could this somehow be cleaned up?

            if (message.Command == "SetLaunchData")
            {
                // Never attach game-provided launch data to a public invite.
                return;
            }
            else if (message.Command == "SetRichPresence")
            {
                ProcessSetRichPresence(message, implicitUpdate);
            }

            if (implicitUpdate)
                UpdatePresence();
        }

        private void AddToThumbnailCache(ulong id, string? url)
        {
            if (url != null)
                _thumbnailCache.Add(new ThumbnailCacheEntry { Id = id, Url = url });
        }

        private async Task UpdatePresenceIconsAsync(ulong? smallImg, ulong? largeImg, bool implicitUpdate, CancellationToken token)
        {
            Debug.Assert(smallImg != null || largeImg != null);

            if (smallImg != null && largeImg != null)
            {
                string?[] urls = await Thumbnails.GetThumbnailUrlsAsync(new List<ThumbnailRequest>
                {
                    new ThumbnailRequest
                    {
                        TargetId = (ulong)smallImg,
                        Type = "Asset",
                        Size = "512x512",
                        IsCircular = false
                    },
                    new ThumbnailRequest
                    {
                        TargetId = (ulong)largeImg,
                        Type = "Asset",
                        Size = "512x512",
                        IsCircular = false
                    }
                }, token);

                string? smallUrl = urls[0];
                string? largeUrl = urls[1];

                AddToThumbnailCache((ulong)smallImg, smallUrl);
                AddToThumbnailCache((ulong)largeImg, largeUrl);

                if (!token.IsCancellationRequested && _currentPresence != null)
                {
                    _currentPresence.Assets.SmallImageKey = smallUrl;
                    _currentPresence.Assets.LargeImageKey = largeUrl;
                }
            }
            else if (smallImg != null)
            {
                string? url = await Thumbnails.GetThumbnailUrlAsync(new ThumbnailRequest
                {
                    TargetId = (ulong)smallImg,
                    Type = "Asset",
                    Size = "512x512",
                    IsCircular = false
                }, token);

                AddToThumbnailCache((ulong)smallImg, url);

                if (!token.IsCancellationRequested && _currentPresence != null)
                    _currentPresence.Assets.SmallImageKey = url;
            }
            else if (largeImg != null)
            {
                string? url = await Thumbnails.GetThumbnailUrlAsync(new ThumbnailRequest
                {
                    TargetId = (ulong)largeImg,
                    Type = "Asset",
                    Size = "512x512",
                    IsCircular = false
                }, token);

                AddToThumbnailCache((ulong)largeImg, url);

                if (!token.IsCancellationRequested && _currentPresence != null)
                    _currentPresence.Assets.LargeImageKey = url;
            }

            _smallImgBeingFetched = null;
            _largeImgBeingFetched = null;

            if (implicitUpdate)
                UpdatePresence();
        }

        private void ProcessSetRichPresence(Message message, bool implicitUpdate)
        {
            const string LOG_IDENT = "DiscordRichPresence::ProcessSetRichPresence";
            Models.BloxstrapRPC.RichPresence? presenceData;

            Debug.Assert(_currentPresence is not null);
            Debug.Assert(_originalPresence is not null);

            if (_fetchThumbnailsToken != null)
            {
                _fetchThumbnailsToken.Cancel();
                _fetchThumbnailsToken = null;
            }

            try
            {
                presenceData = message.Data.Deserialize<Models.BloxstrapRPC.RichPresence>();
            }
            catch (Exception)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to parse message! (JSON deserialization threw an exception)");
                return;
            }

            if (presenceData is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to parse message! (JSON deserialization returned null)");
                return;
            }

            if (presenceData.Details is not null)
            {
                if (presenceData.Details.Length > 128)
                    App.Logger.WriteLine(LOG_IDENT, $"Details cannot be longer than 128 characters");
                else if (presenceData.Details == "<reset>")
                    _currentPresence.Details = _originalPresence.Details;
                else
                    _currentPresence.Details = presenceData.Details;
            }

            if (presenceData.State is not null)
            {
                if (presenceData.State.Length > 128)
                    App.Logger.WriteLine(LOG_IDENT, $"State cannot be longer than 128 characters");
                else if (presenceData.State == "<reset>")
                    _currentPresence.State = _originalPresence.State;
                else
                    _currentPresence.State = presenceData.State;
            }

            if (presenceData.TimestampStart == 0)
                _currentPresence.Timestamps.Start = null;
            else if (presenceData.TimestampStart is not null)
                _currentPresence.Timestamps.StartUnixMilliseconds = presenceData.TimestampStart * 1000;

            if (presenceData.TimestampEnd == 0)
                _currentPresence.Timestamps.End = null;
            else if (presenceData.TimestampEnd is not null)
                _currentPresence.Timestamps.EndUnixMilliseconds = presenceData.TimestampEnd * 1000;

            // set these to start fetching
            ulong? smallImgFetch = null;
            ulong? largeImgFetch = null;

            // only set small image if account display is disabled, doesnt make sense to override it if it is true
            if (presenceData.SmallImage is not null && !App.Settings.Prop.ShowAccountOnRichPresence)
            {
                if (presenceData.SmallImage.Clear)
                {
                    _currentPresence.Assets.SmallImageKey = "";
                    _smallImgBeingFetched = null;
                }
                else if (presenceData.SmallImage.Reset)
                {
                    _currentPresence.Assets.SmallImageText = _originalPresence.Assets.SmallImageText;
                    _currentPresence.Assets.SmallImageKey = _originalPresence.Assets.SmallImageKey;
                    _smallImgBeingFetched = null;
                }
                else
                {
                    if (presenceData.SmallImage.AssetId is not null)
                    {
                        ThumbnailCacheEntry? entry = _thumbnailCache.FirstOrDefault(x => x.Id == presenceData.SmallImage.AssetId);

                        if (entry == null)
                        {
                            smallImgFetch = presenceData.SmallImage.AssetId;
                        }
                        else
                        {
                            _currentPresence.Assets.SmallImageKey = entry.Url;
                            _smallImgBeingFetched = null;
                        }
                    }

                    if (presenceData.SmallImage.HoverText is not null)
                        _currentPresence.Assets.SmallImageText = presenceData.SmallImage.HoverText;
                }
            }

            if (presenceData.LargeImage is not null)
            {
                if (presenceData.LargeImage.Clear)
                {
                    _currentPresence.Assets.LargeImageKey = "";
                    _largeImgBeingFetched = null;
                }
                else if (presenceData.LargeImage.Reset)
                {
                    _currentPresence.Assets.LargeImageText = _originalPresence.Assets.LargeImageText;
                    _currentPresence.Assets.LargeImageKey = _originalPresence.Assets.LargeImageKey;
                    _largeImgBeingFetched = null;
                }
                else
                {
                    if (presenceData.LargeImage.AssetId is not null)
                    {
                        ThumbnailCacheEntry? entry = _thumbnailCache.FirstOrDefault(x => x.Id == presenceData.LargeImage.AssetId);

                        if (entry == null)
                        {
                            largeImgFetch = presenceData.LargeImage.AssetId;
                        }
                        else
                        {
                            _currentPresence.Assets.LargeImageKey = entry.Url;
                            _largeImgBeingFetched = null;
                        }
                    }

                    if (presenceData.LargeImage.HoverText is not null)
                        _currentPresence.Assets.LargeImageText = presenceData.LargeImage.HoverText;
                }
            }

            if (smallImgFetch != null)
                _smallImgBeingFetched = smallImgFetch;
            if (largeImgFetch != null)
                _largeImgBeingFetched = largeImgFetch;

            if (_smallImgBeingFetched != null || _largeImgBeingFetched != null)
            {
                _fetchThumbnailsToken = new CancellationTokenSource();
                _ = UpdatePresenceIconsAsync(_smallImgBeingFetched, _largeImgBeingFetched, implicitUpdate, _fetchThumbnailsToken.Token);
            }
        }

        public void SetVisibility(bool visible)
        {
            App.Logger.WriteLine("DiscordRichPresence::SetVisibility", $"Setting presence visibility ({visible})");

            _visible = visible;

            if (_visible)
                UpdatePresence();
            else
                _rpcClient.ClearPresence();
        }

        private void ChangeGame()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _session?.Cancel();
                _session?.Dispose();
                _session = null;
                _fetchThumbnailsToken?.Cancel();
                _smallImgBeingFetched = _largeImgBeingFetched = null;
                _currentPresence = _originalPresence = null;
                _messageQueue.Clear();
                _rpcClient.ClearPresence();
                if (!_activityWatcher.InGame) return;
                _session = new();
                var token = _session.Token;
                var activity = _activityWatcher.Data;
                _ = Task.Run(async () =>
                {
                    try { await SetCurrentGame(activity, token); }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                    catch (Exception ex) { App.Logger.WriteException(nameof(ChangeGame), ex); }
                });
            }
        }

        private async Task<bool> SetCurrentGame(ActivityData activity, CancellationToken token)
        {
            const string LOG_IDENT = "DiscordRichPresence::SetCurrentGame";
            const string icon = "ryven";
            long placeId = activity.PlaceId;

            App.Logger.WriteLine(LOG_IDENT, $"Setting presence for Place ID {placeId}");

            // preserve time spent playing if we're teleporting between places in the same universe
            var timeStarted = activity.TimeJoined;

            if (activity.RootActivity is not null)
                timeStarted = activity.RootActivity.TimeJoined;

            if (activity.UniverseDetails is null)
            {
                try
                {
                    await UniverseDetails.FetchSingle(activity.UniverseId);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException(LOG_IDENT, ex);
                    Frontend.ShowMessageBox($"{Strings.ActivityWatcher_RichPresenceLoadFailed}\n\n{ex.Message}", MessageBoxImage.Warning);
                    return false;
                }

                activity.UniverseDetails = UniverseDetails.LoadFromCache(activity.UniverseId);
            }

            var universeDetails = activity.UniverseDetails!;

            string smallImage = universeDetails.Thumbnail.ImageUrl ?? icon;
            string smallImageText = universeDetails.Data.Name;

            if (App.Settings.Prop.ShowAccountOnRichPresence)
            {
                var userDetails = await UserDetails.Fetch(activity.UserId);

                smallImage = userDetails.Thumbnail.ImageUrl!;
                smallImageText = $"Playing on {userDetails.Data.DisplayName} (@{userDetails.Data.Name})"; // i.e. "axell (@Axelan_se)"
            }

            if (token.IsCancellationRequested || !_activityWatcher.InGame || activity != _activityWatcher.Data)
            {
                App.Logger.WriteLine(LOG_IDENT, "Aborting presence set because game activity has changed");
                return false;
            }

            string status = _activityWatcher.Data.ServerType switch
            {
                ServerType.Private => "In a private server",
                ServerType.Reserved => "In a reserved server",
                _ => $"by {universeDetails.Data.Creator.Name}" + (universeDetails.Data.Creator.HasVerifiedBadge ? " ☑️" : ""),
            };

            string universeName = universeDetails.Data.Name;

            if (universeName.Length < 2)
                universeName = $"{universeName}\x2800\x2800\x2800";

            var presence = new DiscordRPC.RichPresence
            {
                Details = universeName,
                State = status,
                Timestamps = new Timestamps { Start = timeStarted.ToUniversalTime() },
                Assets = new Assets
                {
                    LargeImageKey = icon,
                    LargeImageText = "Ryven",
                    SmallImageKey = smallImage,
                    SmallImageText = smallImageText
                }
            };

            lock (_gate)
            {
                if (token.IsCancellationRequested || activity != _activityWatcher.Data || !_activityWatcher.InGame) return false;
                PublicSession.Apply(presence, activity, null, !App.Settings.Prop.HideRPCButtons,
                    App.Settings.Prop.DiscordAskToJoin, _native && App.Settings.Prop.DiscordNativeInvites);
                _currentPresence = presence;
                _originalPresence = presence.Clone();
                while (_messageQueue.TryDequeue(out var next)) ProcessRPCMessage(next, false);
                UpdatePresence();
            }
            if (PublicSession.From(activity) is PublicSession session)
                await RefreshAsync(activity, session, presence, token);
            return true;
        }

        private async Task RefreshAsync(ActivityData activity, PublicSession session, DiscordRPC.RichPresence presence, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                GameServer? stats = null;
                int delay = 45;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(25));
                try { stats = await session.FindAsync(App.HttpClient, timeout.Token); }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
                {
                    if (token.IsCancellationRequested) return;
                    delay = 120;
                    App.Logger.WriteLine(nameof(RefreshAsync), $"Count unavailable ({ex.GetType().Name})");
                }
                lock (_gate)
                {
                    if (token.IsCancellationRequested || activity != _activityWatcher.Data || presence != _currentPresence) return;
                    PublicSession.Apply(presence, activity, stats, !App.Settings.Prop.HideRPCButtons,
                        App.Settings.Prop.DiscordAskToJoin, _native && App.Settings.Prop.DiscordNativeInvites);
                    App.Logger.WriteLine(nameof(RefreshAsync), stats == null ? "No matching public server" :
                        $"Population {stats.Playing}/{stats.MaxPlayers}, invites {presence.Secrets != null}");
                    UpdatePresence();
                }
                await Task.Delay(TimeSpan.FromSeconds(delay), token);
            }
        }

        private async Task AnswerAsync(DiscordRPC.Message.JoinRequestMessage request)
        {
            long now = Environment.TickCount64;
            var current = _currentPresence;
            bool approve = false;
            try
            {
                if (_visible && current?.Secrets?.JoinSecret != null && !App.Settings.Prop.HideRPCButtons
                    && now - Interlocked.Read(ref _lastRequest) > 5000 && Interlocked.Exchange(ref _prompting, 1) == 0)
                {
                    try
                    {
                        Interlocked.Exchange(ref _lastRequest, now);
                        approve = await Task.Run(() => MessageBox.Show(
                            $"Allow Discord user @{request.User.Username} to join your current Roblox server?",
                            "Ryven — Join request", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                            == MessageBoxResult.Yes);
                    }
                    finally { Interlocked.Exchange(ref _prompting, 0); }
                }
                lock (_gate)
                {
                    if (!_disposed && Environment.TickCount64 - now < 29000)
                        _rpcClient.Respond(request, approve && _visible && current == _currentPresence &&
                            current?.Secrets?.JoinSecret != null && _activityWatcher.InGame && !App.Settings.Prop.HideRPCButtons);
                }
            }
            catch (Exception ex) { App.Logger.WriteLine(nameof(AnswerAsync), ex.GetType().Name); }
        }

        public void UpdatePresence()
        {
            const string LOG_IDENT = "DiscordRichPresence::UpdatePresence";
            
            if (_currentPresence is null)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Presence is empty, clearing");
                _rpcClient.ClearPresence();
                return;
            }

            App.Logger.WriteLine(LOG_IDENT, $"Updating presence");

            if (_visible)
                _rpcClient.SetPresence(_currentPresence);
        }

        public void Dispose()
        {
            App.Logger.WriteLine("DiscordRichPresence::Dispose", "Cleaning up Discord RPC and Presence");
            lock (_gate)
            {
                _disposed = true;
                _session?.Cancel();
                _session?.Dispose();
                _session = null;
                _fetchThumbnailsToken?.Cancel();
                _smallImgBeingFetched = _largeImgBeingFetched = null;
                _rpcClient.ClearPresence();
            }
            _rpcClient.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
