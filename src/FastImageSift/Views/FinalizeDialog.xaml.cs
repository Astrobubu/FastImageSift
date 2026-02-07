using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using FastImageSift.Models;
using FastImageSift.ViewModels;
using System.ComponentModel;

namespace FastImageSift.Views;

public sealed partial class FinalizeDialog : ContentDialog
{
    public FinalizeViewModel ViewModel { get; }

    public FinalizeDialog(List<ImagePair> pairs, string sourceFolder)
    {
        this.InitializeComponent();
        ViewModel = new FinalizeViewModel(pairs, sourceFolder);
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        // Initialize UI
        UpdateUI();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        DispatcherQueue.TryEnqueue(() => UpdateUI());
    }

    private void UpdateUI()
    {
        TotalImagesText.Text = ViewModel.TotalImages.ToString();
        PairedCountText.Text = ViewModel.PairedCount.ToString();
        UnpairedCountText.Text = ViewModel.UnpairedCount.ToString();

        DestinationFolderBox.Text = ViewModel.DestinationFolder;
        PairedActionCombo.SelectedIndex = ViewModel.SelectedPairedActionIndex;
        KeepUnpairedCheckBox.IsChecked = ViewModel.KeepUnpairedFiles;

        ProgressText.Text = ViewModel.ProgressText;
        ProgressText.Visibility = ViewModel.IsProcessing ? Visibility.Visible : Visibility.Collapsed;
        ProgressBar.Visibility = ViewModel.IsProcessing ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DestinationFolderBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ViewModel.DestinationFolder = DestinationFolderBox.Text;
    }

    private void PairedActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.SelectedPairedActionIndex = PairedActionCombo.SelectedIndex;
    }

    private void KeepUnpairedCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        ViewModel.KeepUnpairedFiles = KeepUnpairedCheckBox.IsChecked ?? true;
    }

    private async void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Defer closing until processing is complete
        var deferral = args.GetDeferral();

        try
        {
            await ViewModel.FinalizeAsync();

            if (!ViewModel.IsComplete)
            {
                // Cancel the close if there was an error
                args.Cancel = true;
            }
        }
        finally
        {
            deferral.Complete();
        }
    }
}
