using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    public partial class LibraryPage
    {
        private readonly LibraryViewModel _model = new();
        private readonly List<(FrameworkElement Panel, ListCollectionView View)> _sections = new();
        private bool _refreshing;
        private string _query = "";

        public LibraryPage()
        {
            DataContext = _model;
            InitializeComponent();
            AddSection(CursorSection, _model.Cursors);
            AddSection(ShiftSection, _model.ShiftLockCursors);
            AddSection(ThemeSection, _model.Themes);
            AddSection(FontSection, _model.Fonts);
            _model.PropertyChanged += (_, _) => UpdateSummary();
            UpdateSummary();
        }

        private void SizeCards(object sender, SizeChangedEventArgs e)
        {
            if (!e.WidthChanged || e.NewSize.Width <= 0)
                return;

            var panel = (WrapPanel)sender;
            int columns = Math.Max(1, (int)(e.NewSize.Width / 200));
            panel.ItemWidth = Math.Floor(e.NewSize.Width / columns);
        }

        private void AddSection(FrameworkElement panel, ObservableCollection<LibraryItemViewModel> items)
        {
            var view = (ListCollectionView)CollectionViewSource.GetDefaultView(items);
            view.Filter = Matches;
            view.LiveFilteringProperties.Add(nameof(LibraryItemViewModel.IsFavorite));
            view.LiveFilteringProperties.Add(nameof(LibraryItemViewModel.IsSelected));
            view.IsLiveFiltering = true;
            // A star change does not change view membership in the unfiltered list.
            items.CollectionChanged += (_, e) =>
            {
                if (e.OldItems != null)
                    foreach (LibraryItemViewModel item in e.OldItems)
                        item.PropertyChanged -= ItemChanged;
                if (e.NewItems != null)
                    foreach (LibraryItemViewModel item in e.NewItems)
                        item.PropertyChanged += ItemChanged;
            };
            foreach (var item in items)
                item.PropertyChanged += ItemChanged;
            _sections.Add((panel, view));
            ((System.Collections.Specialized.INotifyCollectionChanged)view).CollectionChanged += (_, _) => UpdateSummary();
        }

        private void ItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LibraryItemViewModel.IsFavorite))
                UpdateSummary();
        }

        private bool Matches(object value)
        {
            if (value is not LibraryItemViewModel item)
                return false;

            if (Scope.SelectedIndex == 1 && !item.IsFavorite || Scope.SelectedIndex == 2 && !item.IsSelected
                || Scope.SelectedIndex == 3 && !item.IsLocal)
                return false;

            return _query.Length == 0
                || item.Name?.Contains(_query, StringComparison.CurrentCultureIgnoreCase) == true
                || item.Author?.Contains(_query, StringComparison.CurrentCultureIgnoreCase) == true;
        }

        private void FilterChanged(object sender, RoutedEventArgs e)
        {
            if (_sections.Count == 0 || _refreshing)
                return;

            _query = LibrarySearch.Text.Trim();
            _refreshing = true;
            foreach (var section in _sections)
                section.View.Refresh();
            _refreshing = false;
            UpdateSummary();
            Results.ScrollToTop();
        }

        private void UpdateSummary()
        {
            if (_refreshing)
                return;

            int count = 0;
            bool browsing = (Scope.SelectedIndex == 0 || Scope.SelectedIndex == 3) && _query.Length == 0;
            for (int i = 0; i < _sections.Count; i++)
            {
                var (panel, view) = _sections[i];
                bool included = Category.SelectedIndex == 0 || Category.SelectedIndex == i + 1;
                // Keep custom imports available even when the remote catalog is offline.
                bool canImport = panel == CursorSection || panel == ShiftSection || panel == FontSection;
                panel.Visibility = included && (!view.IsEmpty || browsing && canImport)
                    ? Visibility.Visible : Visibility.Collapsed;
                if (included)
                    count += view.Count;
            }

            bool ready = _model.StatusVisibility == Visibility.Collapsed;
            ResultSummary.Text = !ready ? "" : count == 1 ? "1 item" : $"{count} items";
            int favorites = App.Settings.Prop.LibraryFavorites.Count;
            FavoriteCount.Text = favorites == 0 ? "" : favorites == 1 ? "1 favorite" : $"{favorites} favorites";
            Empty.Visibility = ready && count == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyMessage.Text = _query.Length != 0 ? "No matches. Try a different name or creator."
                : Scope.SelectedIndex == 1 ? "No favorites here yet. Star an item and save to keep it."
                : Scope.SelectedIndex == 2 ? "Nothing selected here yet. Choose Use on an item to select it."
                : Scope.SelectedIndex == 3 ? "No imports here yet. Import a cursor or font to get started."
                : "This category is empty.";
        }

        public void FocusSearch()
        {
            LibrarySearch.Focus();
            LibrarySearch.SelectAll();
        }

        private void ResetSearch(object sender, RoutedEventArgs e)
        {
            _refreshing = true;
            LibrarySearch.Clear();
            Category.SelectedIndex = Scope.SelectedIndex = 0;
            _refreshing = false;
            FilterChanged(sender, e);
            FocusSearch();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && LibrarySearch.IsKeyboardFocusWithin)
            {
                LibrarySearch.Clear();
                e.Handled = true;
            }
            base.OnPreviewKeyDown(e);
        }
    }
}
