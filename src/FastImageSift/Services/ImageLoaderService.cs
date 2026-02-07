using NetVips;
using ImageMagick;
using FastImageSift.Models;

namespace FastImageSift.Services;

public class ImageLoaderService : IDisposable
{
    private static bool _netVipsInitialized = false;
    private static readonly object _initLock = new();
    private bool _disposed;

    // Max display width - no need to decode full 50MP images
    private const int MaxDisplayWidth = 3840;

    public ImageLoaderService()
    {
        EnsureNetVipsInitialized();
    }

    private static void EnsureNetVipsInitialized()
    {
        if (_netVipsInitialized) return;

        lock (_initLock)
        {
            if (_netVipsInitialized) return;

            try
            {
                ModuleInitializer.Initialize();

                // Disable VIPS cache - we manage our own cache
                Cache.MaxMem = 0;
                Cache.Max = 0;
                Cache.MaxFiles = 0;
                NetVips.NetVips.Concurrency = 2;

                _netVipsInitialized = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"NetVips initialization failed: {ex.Message}");
            }
        }
    }

    public async Task<LoadedImage?> LoadImageAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            return null;

        try
        {
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (ImageFile.IsJpeg(filePath) && _netVipsInitialized)
                {
                    return LoadWithNetVips(filePath);
                }
                else
                {
                    return LoadWithMagickNet(filePath);
                }
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load image {filePath}: {ex.Message}");
            return null;
        }
    }

    private LoadedImage? LoadWithNetVips(string filePath)
    {
        try
        {
            // Use Thumbnail for shrink-on-load - JPEG decoder skips DCT blocks
            // This is dramatically faster and uses far less memory
            using var image = Image.Thumbnail(filePath, MaxDisplayWidth,
                height: MaxDisplayWidth,
                size: Enums.Size.Down); // only shrink, never enlarge

            // Build BGRA output - track all intermediates for disposal
            var toDispose = new List<Image>();

            try
            {
                var current = image;

                // Convert to sRGB if needed
                if (current.Interpretation != Enums.Interpretation.Srgb)
                {
                    var converted = current.Colourspace(Enums.Interpretation.Srgb);
                    toDispose.Add(converted);
                    current = converted;
                }

                // Ensure 3 bands
                if (current.Bands == 1)
                {
                    var joined = current.Bandjoin(current, current);
                    toDispose.Add(joined);
                    current = joined;
                }

                // Add alpha
                if (current.Bands == 3)
                {
                    var withAlpha = current.Bandjoin(255);
                    toDispose.Add(withAlpha);
                    current = withAlpha;
                }

                // Swap RGBA -> BGRA
                var bands = current.Bandsplit();
                foreach (var band in bands) toDispose.Add(band);

                var bgra = bands[2].Bandjoin(bands[1], bands[0], bands[3]);
                toDispose.Add(bgra);

                var width = current.Width;
                var height = current.Height;
                var data = bgra.WriteToMemory<byte>();

                return new LoadedImage(data, width, height, data.Length);
            }
            finally
            {
                // Dispose all intermediates (not the original - handled by using)
                foreach (var img in toDispose)
                    img.Dispose();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"NetVips failed for {filePath}: {ex.Message}, falling back to Magick.NET");
            return LoadWithMagickNet(filePath);
        }
    }

    private LoadedImage? LoadWithMagickNet(string filePath)
    {
        using var image = new MagickImage(filePath);

        // Downscale if larger than display
        if (image.Width > MaxDisplayWidth || image.Height > MaxDisplayWidth)
        {
            image.Resize((uint)MaxDisplayWidth, (uint)MaxDisplayWidth);
        }

        if (image.ColorSpace != ColorSpace.sRGB)
        {
            image.ColorSpace = ColorSpace.sRGB;
        }

        image.Alpha(AlphaOption.Set);
        var pixels = image.GetPixelsUnsafe();
        var data = pixels.ToByteArray(PixelMapping.BGRA);

        if (data == null)
            return null;

        return new LoadedImage(
            data,
            (int)image.Width,
            (int)image.Height,
            data.Length
        );
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }
}

public class LoadedImage : IDisposable
{
    public byte[] PixelData { get; }
    public int Width { get; }
    public int Height { get; }
    public long MemorySize { get; }

    public LoadedImage(byte[] pixelData, int width, int height, long memorySize)
    {
        PixelData = pixelData;
        Width = width;
        Height = height;
        MemorySize = memorySize;
    }

    public void Dispose()
    {
        // PixelData will be garbage collected
    }
}
