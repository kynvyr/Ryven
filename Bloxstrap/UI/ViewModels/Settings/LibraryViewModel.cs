using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Microsoft.Win32;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Models.APIs.Library;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class LibraryItemViewModel : NotifyPropertyChangedViewModel
    {
        private readonly string _favoriteKey;

        public LibraryItemViewModel(string category, string id)
        {
            Id = id;
            // IDs (especially "custom") can occur in more than one category.
            _favoriteKey = $"{category}/{id}";
        }

        public string Id { get; }

        public bool IsFavorite
        {
            get => App.Settings.Prop.LibraryFavorites.Contains(_favoriteKey);
            set
            {
                if (value)
                    App.Settings.Prop.LibraryFavorites.Add(_favoriteKey);
                else
                    App.Settings.Prop.LibraryFavorites.Remove(_favoriteKey);

                OnPropertyChanged(nameof(IsFavorite));
            }
        }

        public string Name { get; init; } = null!;

        public string Author { get; init; } = "";

        public string PreviewUrl { get; init; } = null!;

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
                OnPropertyChanged(nameof(ButtonText));
            }
        }

        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(ButtonText));
            }
        }

        public string ButtonText => IsBusy ? "Downloading..." : IsSelected ? "Remove" : "Use";

        public IAsyncRelayCommand ToggleCommand { get; init; } = null!;
    }

    public class LibraryViewModel : NotifyPropertyChangedViewModel
    {
        private readonly FontModPresetTask _fontTask = new();

        private readonly LibraryCursorTask _cursorTask = new(RyvenLibrary.ArrowCursor);

        private readonly LibraryCursorTask _shiftLockTask = new(RyvenLibrary.ShiftLockCursor);

        private readonly LibraryCursorTask _skyboxTask = new(RyvenLibrary.Skybox);

        // sound packs are gone from the library; saving takes out one that was applied before
        private readonly LibrarySoundTask _soundTask = new() { NewState = "" };

        public ObservableCollection<LibraryItemViewModel> Fonts { get; } = new();

        public ObservableCollection<LibraryItemViewModel> Cursors { get; } = new();

        public ObservableCollection<LibraryItemViewModel> ShiftLockCursors { get; } = new();

        public ObservableCollection<LibraryItemViewModel> Skyboxes { get; } = new();

        public ObservableCollection<LibraryItemViewModel> Themes { get; } = new();

        public string StatusText { get; private set; } = "Loading the Ryven library...";

        public Visibility RetryVisibility { get; private set; } = Visibility.Collapsed;

        public Visibility StatusVisibility => String.IsNullOrEmpty(StatusText) ? Visibility.Collapsed : Visibility.Visible;

        public ICommand OpenLibraryOnGitHubCommand => new RelayCommand(() => Utilities.ShellExecute($"https://github.com/{App.ProjectRepository}/tree/main/library"));

        public ICommand ExportConfigCommand => new RelayCommand(ExportConfig);

        public ICommand ImportConfigCommand => new AsyncRelayCommand(ImportConfig);

        public ICommand ImportCursorCommand => new RelayCommand(() => ImportCustomCursor(Cursors, _cursorTask, RyvenLibrary.ArrowCursor));

        public ICommand ImportShiftLockCommand => new RelayCommand(() => ImportCustomCursor(ShiftLockCursors, _shiftLockTask, RyvenLibrary.ShiftLockCursor));

        public ICommand ImportFontCommand => new RelayCommand(ImportCustomFont);

        private const string PictureFileFilter = "Pictures (*.png;*.jpg;*.jpeg;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp";

        private const string ConfigFileFilter = "Ryven config (*.ryven)|*.ryven";

        public IAsyncRelayCommand RetryCommand { get; }

        public LibraryViewModel()
        {
            RetryCommand = new AsyncRelayCommand(Load);
            _ = RetryCommand.ExecuteAsync(null);
        }

        private void SetStatus(string text, bool failed = false)
        {
            RetryVisibility = failed ? Visibility.Visible : Visibility.Collapsed;
            OnPropertyChanged(nameof(RetryVisibility));
            StatusText = text;
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusVisibility));
        }

        private async Task Load()
        {
            const string LOG_IDENT = "LibraryViewModel::Load";

            SetStatus("Loading the Ryven library...");

            try
            {
                Populate(await RyvenLibrary.GetIndex());
                SetStatus("");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                // Roll back a partial catalog while preserving any local imports made offline.
                foreach (var items in new[] { Cursors, ShiftLockCursors, Skyboxes, Themes, Fonts })
                    foreach (var item in items.Where(x => x.Id != RyvenLibrary.CustomId).ToList())
                        items.Remove(item);

                SetStatus("Couldn't load the library. Check your connection and try again.", failed: true);
            }
        }

        private void Populate(LibraryIndex index)
        {
            string? appliedFont = RyvenLibrary.GetAppliedFontId();

            AddCursors(index.Cursors, Cursors, _cursorTask, RyvenLibrary.ArrowCursor);
            AddCursors(index.ShiftLockCursors, ShiftLockCursors, _shiftLockTask, RyvenLibrary.ShiftLockCursor);
            AddCursors(index.Skyboxes, Skyboxes, _skyboxTask, RyvenLibrary.Skybox);

            string? appliedTheme = App.Settings.Prop.LauncherTheme?.Id;

            // themes with missing or malformed colours are left out rather than shown broken
            foreach (var theme in index.Themes.Where(x => Bloxstrap.Utility.RyvenTheme.Parse(x) is not null))
            {
                LibraryItemViewModel item = null!;
                item = new LibraryItemViewModel("themes", theme.Id)
                {
                    Name = theme.Name,
                    Author = theme.Author,
                    PreviewUrl = RyvenLibrary.PreviewUrl(theme.Preview),
                    IsSelected = theme.Id == appliedTheme,
                    ToggleCommand = new AsyncRelayCommand(() => ToggleTheme(theme, item))
                };
                Themes.Add(item);
            }

            string? customFont = RyvenLibrary.GetCustomFont();

            if (customFont is not null && !Fonts.Any(x => x.Id == RyvenLibrary.CustomId))
                AddCustomFontItem(customFont, appliedFont == RyvenLibrary.CustomId);

            if (Fonts.Any(x => x.IsSelected))
                appliedFont = null;

            foreach (var font in index.Fonts.Where(x => x.Id != RyvenLibrary.CustomId))
            {
                LibraryItemViewModel item = null!;
                item = new LibraryItemViewModel("fonts", font.Id)
                {
                    Name = font.Name,
                    Author = font.Author,
                    PreviewUrl = RyvenLibrary.PreviewUrl(font.Preview),
                    IsSelected = font.Id == appliedFont,
                    ToggleCommand = new AsyncRelayCommand(() => ToggleFont(font, item))
                };
                Fonts.Add(item);
            }
        }

        private void AddCursors(List<LibraryCursor> cursors, ObservableCollection<LibraryItemViewModel> items, LibraryCursorTask task, CursorKind kind)
        {
            string? customPreview = RyvenLibrary.GetCustomCursorPreview(kind);

            if (customPreview is not null && !items.Any(x => x.Id == RyvenLibrary.CustomId))
                items.Add(CustomCursorItem(customPreview, items, task, kind));

            foreach (var cursor in cursors.Where(x => x.Id != RyvenLibrary.CustomId))
            {
                LibraryItemViewModel item = null!;
                item = new LibraryItemViewModel(kind.Folder, cursor.Id)
                {
                    Name = cursor.Name,
                    Author = cursor.Author,
                    PreviewUrl = RyvenLibrary.PreviewUrl(cursor.Preview),
                    IsSelected = cursor.Id == task.NewState,
                    ToggleCommand = new AsyncRelayCommand(() => ToggleCursor(cursor, item, items, task, kind))
                };
                items.Add(item);
            }
        }

        private void ImportCustomFont()
        {
            var dialog = new OpenFileDialog { Filter = "Font files (*.ttf;*.otf)|*.ttf;*.otf" };

            if (dialog.ShowDialog() != true)
                return;

            string path;

            try
            {
                path = RyvenLibrary.ImportFont(dialog.FileName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LibraryViewModel::ImportCustomFont", ex);
                Frontend.ShowMessageBox($"Couldn't use that font: {ex.Message}", MessageBoxImage.Error);
                return;
            }

            var old = Fonts.FirstOrDefault(x => x.Id == RyvenLibrary.CustomId);

            if (old is not null)
                Fonts.Remove(old);

            AddCustomFontItem(path, true);
            _fontTask.NewState = path; // a new file name each import, so Save always copies it
        }

        private void AddCustomFontItem(string path, bool selected)
        {
            LibraryItemViewModel item = null!;
            item = new LibraryItemViewModel("fonts", RyvenLibrary.CustomId)
            {
                Name = "Your font",
                Author = Path.GetFileName(path).EndsWith(".otf") ? "Imported OTF" : "Imported TTF",
                PreviewUrl = RenderFontPreview(path),
                IsSelected = selected,
                ToggleCommand = new AsyncRelayCommand(() =>
                {
                    bool use = !item.IsSelected;
                    _fontTask.NewState = use ? path : "";

                    foreach (var other in Fonts)
                        other.IsSelected = use && other == item;

                    return Task.CompletedTask;
                })
            };

            Fonts.Insert(0, item);

            if (selected)
                foreach (var other in Fonts)
                    other.IsSelected = other == item;
        }

        /// <summary>
        /// Draws "Ryven 123" in an imported font on a card like the library's own font previews, and returns the PNG's path
        /// </summary>
        private static string RenderFontPreview(string fontPath)
        {
            const int width = 320, height = 120;
            string preview = Path.ChangeExtension(fontPath, ".png");

            if (File.Exists(preview))
                return preview;

            try
            {
                var family = System.Windows.Media.Fonts.GetFontFamilies(new Uri(fontPath)).First();
                var typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

                FormattedText text;
                double size = 64;

                do // largest size that fits with some padding
                {
                    text = new FormattedText("Ryven 123", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, Brushes.White, 1);
                    size -= 2;
                }
                while (size > 10 && (text.Width > width - 40 || text.Height > height - 24));

                var visual = new DrawingVisual();

                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(28, 21, 39)), null, new Rect(0, 0, width, height), 14, 14);
                    dc.DrawText(text, new Point((width - text.Width) / 2, (height - text.Height) / 2));
                }

                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));

                using var stream = File.Create(preview);
                encoder.Save(stream);
            }
            catch (Exception ex)
            {
                // the font still works without a preview
                App.Logger.WriteException("LibraryViewModel::RenderFontPreview", ex);
            }

            return preview;
        }

        private static LibraryItemViewModel CustomCursorItem(string preview, ObservableCollection<LibraryItemViewModel> items, LibraryCursorTask task, CursorKind kind)
        {
            LibraryItemViewModel item = null!;
            item = new LibraryItemViewModel(kind.Folder, RyvenLibrary.CustomId)
            {
                Name = "Your picture",
                Author = "Imported",
                PreviewUrl = preview,
                IsSelected = task.NewState == RyvenLibrary.CustomId,
                ToggleCommand = new AsyncRelayCommand(() =>
                {
                    bool use = !item.IsSelected;
                    task.NewState = use ? RyvenLibrary.CustomId : "";

                    foreach (var other in items)
                        other.IsSelected = use && other == item;

                    return Task.CompletedTask;
                })
            };
            return item;
        }

        private void ImportCustomCursor(ObservableCollection<LibraryItemViewModel> items, LibraryCursorTask task, CursorKind kind)
        {
            var dialog = new OpenFileDialog { Filter = PictureFileFilter };

            if (dialog.ShowDialog() != true)
                return;

            // shift lock markers sit in the middle of the screen, so only normal cursors can have a tip
            bool tipTopLeft = kind == RyvenLibrary.ArrowCursor && Frontend.ShowMessageBox(
                "Is this an arrow or a pointer?\n\nYes: clicks land on its top-left tip.\nNo: clicks land in its centre, for shapes like hearts or crosshairs.",
                MessageBoxImage.Question, MessageBoxButton.YesNo) == MessageBoxResult.Yes;

            string preview;

            try
            {
                preview = RyvenLibrary.ImportCursor(kind, dialog.FileName, tipTopLeft);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LibraryViewModel::ImportCustomCursor", ex);
                Frontend.ShowMessageBox($"Couldn't use that picture: {ex.Message}", MessageBoxImage.Error);
                return;
            }

            var old = items.FirstOrDefault(x => x.Id == RyvenLibrary.CustomId);

            if (old is not null)
                items.Remove(old);

            var item = CustomCursorItem(preview, items, task, kind);
            items.Insert(0, item);

            task.NewState = RyvenLibrary.CustomId;
            task.Reapply(); // the files changed even if the custom cursor was already in use

            foreach (var other in items)
                other.IsSelected = other == item;
        }

        private async Task ToggleCursor(LibraryCursor cursor, LibraryItemViewModel item, ObservableCollection<LibraryItemViewModel> items, LibraryCursorTask task, CursorKind kind)
        {
            if (item.IsSelected)
            {
                task.NewState = "";
                item.IsSelected = false;
                return;
            }

            if (!await Download(item, () => RyvenLibrary.DownloadCursor(kind, cursor)))
                return;

            task.NewState = cursor.Id;

            foreach (var other in items)
                other.IsSelected = other == item;

            // the Graphics page's Gray sky flag paints over any skybox
            if (kind == RyvenLibrary.Skybox && App.FastFlags.GetValue(GraphicsProfiles.SkyGray) == "True")
            {
                App.FastFlags.SetValue(GraphicsProfiles.SkyGray, null);
                Frontend.ShowMessageBox("Gray sky was on, which hides skyboxes, so Ryven turned it off. You can turn it back on from the Graphics page.", MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// Themes are only colours, so there's nothing to download: the change shows straight away and is kept on Save
        /// </summary>
        private Task ToggleTheme(LibraryTheme theme, LibraryItemViewModel item)
        {
            bool use = !item.IsSelected;

            App.Settings.Prop.LauncherTheme = use ? theme : null;

            foreach (var other in Themes)
                other.IsSelected = use && other == item;

            foreach (var window in Application.Current.Windows.OfType<UI.Elements.Base.WpfUiWindow>())
                window.ApplyTheme();

            return Task.CompletedTask;
        }

        private async Task ToggleFont(LibraryFont font, LibraryItemViewModel item)
        {
            if (item.IsSelected)
            {
                _fontTask.NewState = "";
                item.IsSelected = false;
                return;
            }

            string? path = null;

            if (!await Download(item, async () => path = await RyvenLibrary.DownloadFont(font)))
                return;

            _fontTask.NewState = path!;

            foreach (var other in Fonts)
                other.IsSelected = other == item;
        }

        private void ExportConfig()
        {
            var dialog = new SaveFileDialog
            {
                Filter = ConfigFileFilter,
                FileName = "My Ryven config" + RyvenConfig.FileExtension
            };

            if (dialog.ShowDialog() != true)
                return;

            var config = new RyvenConfig
            {
                Name = Path.GetFileNameWithoutExtension(dialog.FileName),
                FastFlags = new(App.FastFlags.Prop.ToDictionary(x => x.Key, x => x.Value.ToString()!)),
                // imported pictures only exist on this PC, so they're left out of shared configs
                Cursor = Cursors.FirstOrDefault(x => x.IsSelected && x.Id != RyvenLibrary.CustomId)?.Id,
                ShiftLockCursor = ShiftLockCursors.FirstOrDefault(x => x.IsSelected && x.Id != RyvenLibrary.CustomId)?.Id,
                Font = Fonts.FirstOrDefault(x => x.IsSelected && x.Id != RyvenLibrary.CustomId)?.Id,
                Skybox = Skyboxes.FirstOrDefault(x => x.IsSelected)?.Id
            };

            try
            {
                File.WriteAllText(dialog.FileName, config.Serialize());
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LibraryViewModel::ExportConfig", ex);
                Frontend.ShowMessageBox($"Couldn't save your config: {ex.Message}", MessageBoxImage.Error);
                return;
            }

            Frontend.ShowMessageBox($"Saved! Send {Path.GetFileName(dialog.FileName)} to a friend and they can load it with Import config.", MessageBoxImage.Information);
        }

        private async Task ImportConfig()
        {
            var dialog = new OpenFileDialog { Filter = ConfigFileFilter };

            if (dialog.ShowDialog() != true)
                return;

            RyvenConfig config;

            try
            {
                if (new FileInfo(dialog.FileName).Length > 1024 * 1024)
                    throw new InvalidDataException("The file is too big to be a Ryven config.");

                config = RyvenConfig.Parse(File.ReadAllText(dialog.FileName));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LibraryViewModel::ImportConfig", ex);
                Frontend.ShowMessageBox($"Couldn't load that config: {ex.Message}", MessageBoxImage.Error);
                return;
            }

            var cursor = Cursors.FirstOrDefault(x => x.Id == config.Cursor && x.Id != RyvenLibrary.CustomId);
            var font = Fonts.FirstOrDefault(x => x.Id == config.Font && x.Id != RyvenLibrary.CustomId);
            var shiftLock = ShiftLockCursors.FirstOrDefault(x => x.Id == config.ShiftLockCursor && x.Id != RyvenLibrary.CustomId);
            var skybox = Skyboxes.FirstOrDefault(x => x.Id == config.Skybox);

            string summary = $"Load \"{config.Name}\"?\n\n"
                + $"Fast Flags: {config.FastFlags.Count} (yours with the same name get replaced)\n"
                + $"Cursor: {cursor?.Name ?? "none"}\n"
                + $"Shift lock cursor: {shiftLock?.Name ?? "none"}\n"
                + $"Font: {font?.Name ?? "none"}\n"
                + $"Skybox: {skybox?.Name ?? "none"}\n"
                + "\n"
                + "Click Save afterwards to apply it.";

            if (Frontend.ShowMessageBox(summary, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            if (!Frontend.ConfirmUnlistedFlags(config.FastFlags.Keys))
                return;

            foreach (var pair in config.FastFlags)
                App.FastFlags.SetValue(pair.Key, pair.Value);

            // shared configs only pick library items; anything not in the library (or already chosen) is left alone
            if (cursor is not null && !cursor.IsSelected)
                await cursor.ToggleCommand.ExecuteAsync(null);

            if (font is not null && !font.IsSelected)
                await font.ToggleCommand.ExecuteAsync(null);

            if (shiftLock is not null && !shiftLock.IsSelected)
                await shiftLock.ToggleCommand.ExecuteAsync(null);

            if (skybox is not null && !skybox.IsSelected)
                await skybox.ToggleCommand.ExecuteAsync(null);
        }

        private async Task<bool> Download(LibraryItemViewModel item, Func<Task> download)
        {
            item.IsBusy = true;

            try
            {
                await download();
                return true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("LibraryViewModel::Download", ex);
                Frontend.ShowMessageBox($"Couldn't download {item.Name}: {ex.Message}", MessageBoxImage.Error);
                return false;
            }
            finally
            {
                item.IsBusy = false;
            }
        }
    }
}
