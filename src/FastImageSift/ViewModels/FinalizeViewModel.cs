using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastImageSift.Models;
using FastImageSift.Services;

namespace FastImageSift.ViewModels;

public partial class FinalizeViewModel : ObservableObject
{
    private readonly FileSystemService _fileSystem;
    private readonly List<ImagePair> _pairs;
    private readonly string _sourceFolder;

    [ObservableProperty]
    private string _destinationFolder = "Keepers";

    [ObservableProperty]
    private int _selectedPairedActionIndex = 0; // 0=Both, 1=RawOnly, 2=JpegOnly

    [ObservableProperty]
    private bool _keepUnpairedFiles = true;

    [ObservableProperty]
    private int _totalImages;

    [ObservableProperty]
    private int _pairedCount;

    [ObservableProperty]
    private int _unpairedCount;

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private string _progressText = "";

    public bool IsComplete { get; private set; }

    public FinalizeViewModel(List<ImagePair> pairs, string sourceFolder)
    {
        _fileSystem = new FileSystemService();
        _pairs = pairs;
        _sourceFolder = sourceFolder;

        TotalImages = pairs.Count;
        PairedCount = pairs.Count(p => p.IsPaired);
        UnpairedCount = pairs.Count(p => !p.IsPaired);
    }

    [RelayCommand]
    public async Task FinalizeAsync()
    {
        if (IsProcessing) return;

        IsProcessing = true;
        IsComplete = false;

        try
        {
            var destFolder = Path.Combine(_sourceFolder, DestinationFolder);
            Directory.CreateDirectory(destFolder);

            var options = new FinalizeOptions
            {
                DestinationFolder = destFolder,
                PairedAction = (PairedFileAction)SelectedPairedActionIndex,
                KeepUnpairedFiles = KeepUnpairedFiles
            };

            int processed = 0;
            foreach (var pair in _pairs)
            {
                processed++;
                ProgressText = $"Moving {processed}/{TotalImages}...";

                await Task.Run(() =>
                {
                    _fileSystem.MoveForFinalize(pair, destFolder, options);
                });
            }

            ProgressText = $"Complete! Moved to {DestinationFolder}";
            IsComplete = true;
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    public PairedFileAction GetPairedAction()
    {
        return (PairedFileAction)SelectedPairedActionIndex;
    }
}
