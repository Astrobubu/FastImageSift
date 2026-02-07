using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using FastImageSift.ViewModels;
using FastImageSift.Models;
using Windows.System;
using System.ComponentModel;

namespace FastImageSift.Views;

public sealed partial class MainWindow : Window
{
    public ImageViewerViewModel ViewModel { get; }
    private bool _isNavigating;
    private bool _isFullScreen;
    private bool _isDialogOpen;
    private int _lastFilmstripCount = -1;
    private Border? _selectedThumbnail;

    public MainWindow()
    {
        this.InitializeComponent();

        // Store reference for folder picker
        App.Current.SetMainWindow(this);

        ViewModel = new ImageViewerViewModel();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        // Only use PreviewKeyDown to avoid double-firing
        RootGrid.PreviewKeyDown += OnPreviewKeyDown;

        // Make grid focusable for keyboard events
        RootGrid.IsTabStop = true;
        RootGrid.Focus(FocusState.Programmatic);

        // Re-focus grid only when nothing else in the tree has focus
        RootGrid.LostFocus += (s, e) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_isDialogOpen) return;
                var focused = FocusManager.GetFocusedElement(this.Content.XamlRoot);
                if (focused == null)
                    RootGrid.Focus(FocusState.Programmatic);
            });
        };

        // Mouse wheel horizontal scroll for filmstrip
        FilmstripScroller.PointerWheelChanged += (s, e) =>
        {
            var delta = e.GetCurrentPoint(FilmstripScroller).Properties.MouseWheelDelta;
            var newOffset = FilmstripScroller.HorizontalOffset - delta;
            FilmstripScroller.ChangeView(Math.Max(0, newOffset), null, null, true);
            e.Handled = true;
        };

        // Set dark title bar
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var titleBar = this.AppWindow.TitleBar;
            titleBar.ExtendsContentIntoTitleBar = false;
            titleBar.ButtonBackgroundColor = Windows.UI.Color.FromArgb(255, 37, 37, 37);
            titleBar.ButtonForegroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255);
            titleBar.BackgroundColor = Windows.UI.Color.FromArgb(255, 37, 37, 37);
            titleBar.ForegroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255);
        }

        // Set app icon
        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (System.IO.File.Exists(iconPath))
            this.AppWindow.SetIcon(iconPath);

        // Set initial window size
        this.AppWindow.Resize(new Windows.Graphics.SizeInt32(1400, 900));

        // Initial UI state
        PopulateRecentFolders();
        UpdateUI();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        DispatcherQueue.TryEnqueue(() => UpdateUI());
    }

    private void UpdateUI()
    {
        var hasImages = ViewModel.HasImages;

        EmptyStatePanel.Visibility = hasImages ? Visibility.Collapsed : Visibility.Visible;
        MainImage.Visibility = hasImages ? Visibility.Visible : Visibility.Collapsed;
        PrevButton.Visibility = hasImages ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Visibility = hasImages ? Visibility.Visible : Visibility.Collapsed;
        RawBadge.Visibility = ViewModel.HasRawPair ? Visibility.Visible : Visibility.Collapsed;
        LoadingRing.IsActive = ViewModel.IsLoading;

        // Nav arrow enable/disable
        PrevButton.IsEnabled = hasImages && ViewModel.CurrentIndex > 0;
        NextButton.IsEnabled = hasImages && ViewModel.CurrentIndex < ViewModel.TotalCount - 1;

        // Toolbar buttons
        BackButton.IsEnabled = hasImages;
        DeleteButton.IsEnabled = hasImages;
        UndoButton.IsEnabled = ViewModel.CanUndo;
        FinalizeToolbarButton.IsEnabled = hasImages;

        // Text
        EmptyStatusText.Text = ViewModel.StatusText;
        CounterText.Text = ViewModel.StatusText;
        FileNameText.Text = ViewModel.CurrentFileName;
        MainImage.Source = ViewModel.CurrentImage;

        // Filmstrip
        if (ViewModel.TotalCount != _lastFilmstripCount)
        {
            _lastFilmstripCount = ViewModel.TotalCount;
            BuildFilmstrip();
        }
        else if (hasImages)
        {
            UpdateFilmstripSelection();
        }

        if (!hasImages)
        {
            FilmstripPanel.Visibility = Visibility.Collapsed;
            PopulateRecentFolders();
        }
    }

    #region Filmstrip

    private void BuildFilmstrip()
    {
        FilmstripContainer.Children.Clear();
        _selectedThumbnail = null;

        if (!ViewModel.HasImages)
        {
            FilmstripPanel.Visibility = Visibility.Collapsed;
            return;
        }

        FilmstripPanel.Visibility = Visibility.Visible;
        var pairs = ViewModel.Pairs;

        for (int i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            var index = i;

            var border = new Border
            {
                Width = 68,
                Height = 68,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 50, 50)),
                Margin = new Thickness(1)
            };

            var displayPath = pair.DisplayFile.FullPath;

            if (ImageFile.IsJpeg(displayPath))
            {
                var image = new Image
                {
                    Stretch = Stretch.UniformToFill
                };
                var bmp = new BitmapImage
                {
                    DecodePixelWidth = 100
                };
                bmp.UriSource = new Uri(displayPath);
                image.Source = bmp;
                border.Child = image;
            }
            else
            {
                // RAW-only placeholder
                border.Child = new TextBlock
                {
                    Text = "RAW",
                    FontSize = 10,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(
                        Windows.UI.Color.FromArgb(255, 255, 107, 53)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            border.PointerPressed += (s, e) =>
            {
                _ = NavigateAsync(() => ViewModel.GoToImageAsync(index));
            };

            FilmstripContainer.Children.Add(border);
        }

        UpdateFilmstripSelection();
    }

    private void UpdateFilmstripSelection()
    {
        if (!ViewModel.HasImages) return;

        if (_selectedThumbnail != null)
            _selectedThumbnail.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        var idx = ViewModel.CurrentIndex;
        if (idx >= 0 && idx < FilmstripContainer.Children.Count)
        {
            var border = (Border)FilmstripContainer.Children[idx];
            border.BorderBrush = (SolidColorBrush)Application.Current.Resources["AccentBrush"];
            _selectedThumbnail = border;
            ScrollToThumbnail(idx);
        }
    }

    private void ScrollToThumbnail(int index)
    {
        var itemWidth = 72; // 68 + margins/spacing
        var targetOffset = index * itemWidth - FilmstripScroller.ViewportWidth / 2 + itemWidth / 2;
        FilmstripScroller.ChangeView(Math.Max(0, targetOffset), null, null);
    }

    #endregion

    #region Recent Folders

    private void PopulateRecentFolders()
    {
        RecentFoldersList.Children.Clear();
        var recent = ViewModel.RecentFolders;

        if (recent.Count == 0)
        {
            RecentFoldersPanel.Visibility = Visibility.Collapsed;
            return;
        }

        RecentFoldersPanel.Visibility = Visibility.Visible;

        foreach (var folder in recent)
        {
            var folderName = System.IO.Path.GetFileName(folder);
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 8, 12, 8),
                Tag = folder
            };

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = folderName,
                FontSize = 14,
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.White)
            });
            sp.Children.Add(new TextBlock
            {
                Text = folder,
                FontSize = 11,
                Foreground = new SolidColorBrush(
                    Windows.UI.Color.FromArgb(255, 140, 140, 140)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            btn.Content = sp;
            btn.Click += RecentFolderButton_Click;
            RecentFoldersList.Children.Add(btn);
        }
    }

    private async void RecentFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string folder)
        {
            _lastFilmstripCount = -1;
            await ViewModel.LoadFolderAsync(folder);
        }
    }

    #endregion

    #region Keyboard

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool handled = HandleKeyPress(e.Key, IsCtrlPressed());
        if (handled)
            e.Handled = true;
    }

    private bool IsCtrlPressed()
    {
        var state = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
        return state.HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    private bool HandleKeyPress(VirtualKey key, bool ctrlPressed)
    {
        if (_isNavigating)
            return true;

        switch (key)
        {
            case VirtualKey.Right:
            case VirtualKey.D:
                _ = NavigateAsync(() => ViewModel.NextImageAsync());
                return true;

            case VirtualKey.Left:
            case VirtualKey.A:
                _ = NavigateAsync(() => ViewModel.PreviousImageAsync());
                return true;

            case VirtualKey.Delete:
            case VirtualKey.X:
                _ = NavigateAsync(() => ViewModel.DeleteCurrentAsync());
                return true;

            case VirtualKey.Z when ctrlPressed:
                _ = NavigateAsync(() => ViewModel.UndoDeleteAsync());
                return true;

            case VirtualKey.O when ctrlPressed:
                _lastFilmstripCount = -1;
                _ = ViewModel.OpenFolderAsync();
                return true;

            case VirtualKey.F when ctrlPressed:
                _ = ShowFinalizeDialogAsync();
                return true;

            case VirtualKey.F:
                ToggleFullScreen();
                return true;

            case VirtualKey.Escape:
                if (_isFullScreen)
                {
                    ToggleFullScreen();
                    return true;
                }
                return false;

            default:
                return false;
        }
    }

    #endregion

    #region Navigation

    private async Task NavigateAsync(Func<Task> action)
    {
        if (_isNavigating) return;
        _isNavigating = true;
        try
        {
            await action();
        }
        finally
        {
            _isNavigating = false;
        }
    }

    private void ToggleFullScreen()
    {
        if (_isFullScreen)
        {
            this.AppWindow.SetPresenter(AppWindowPresenterKind.Default);
            _isFullScreen = false;
        }
        else
        {
            this.AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            _isFullScreen = true;
        }
    }

    #endregion

    #region Button Handlers

    private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        _lastFilmstripCount = -1;
        await ViewModel.OpenFolderAsync();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        _lastFilmstripCount = -1;
        ViewModel.GoBack();
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        _ = NavigateAsync(() => ViewModel.DeleteCurrentAsync());
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        _ = NavigateAsync(() => ViewModel.UndoDeleteAsync());
    }

    private void FullscreenButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleFullScreen();
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        _ = NavigateAsync(() => ViewModel.PreviousImageAsync());
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        _ = NavigateAsync(() => ViewModel.NextImageAsync());
    }

    private async void FinalizeButton_Click(object sender, RoutedEventArgs e)
    {
        await ShowFinalizeDialogAsync();
    }

    #endregion

    #region Finalize Dialog

    private async Task ShowFinalizeDialogAsync()
    {
        if (!ViewModel.HasImages || _isDialogOpen)
            return;

        var pairs = ViewModel.GetRemainingPairs();
        var folder = ViewModel.GetCurrentFolder();

        if (pairs.Count == 0 || folder == null)
            return;

        _isDialogOpen = true;
        try
        {
            var dialog = new FinalizeDialog(pairs, folder);
            dialog.XamlRoot = this.Content.XamlRoot;

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary && dialog.ViewModel.IsComplete)
            {
                _lastFilmstripCount = -1;
                await ViewModel.LoadFolderAsync(folder);
            }
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    #endregion
}
