# FastImageSift

A fast, keyboard-driven image sifting and culling tool for photographers. Built with WinUI 3 and optimized for rapid JPEG + RAW workflow.

![FastImageSift](screenshot.png)

## Features

- **Fast image loading** - NetVips for JPEGs (shrink-on-load), Magick.NET for RAW formats
- **RAW + JPEG pairing** - Automatically pairs RAW and JPEG files by name
- **Thumbnail filmstrip** - Bottom strip with clickable thumbnails for quick navigation
- **Keyboard-driven workflow** - Navigate, delete, and manage images without touching the mouse
- **Undo support** - Deleted images go to the Recycle Bin with full undo
- **Finalize** - Move remaining images to a subfolder with options for paired file handling
- **Session recovery** - Crash-safe deletion tracking, resume where you left off
- **Recent folders** - Quick access to previously opened folders
- **Fullscreen mode** - Distraction-free viewing

## Keyboard Shortcuts

| Key | Action |
|-----|--------|
| `Arrow Left` / `A` | Previous image |
| `Arrow Right` / `D` | Next image |
| `Del` / `X` | Delete current image |
| `Ctrl+Z` | Undo delete |
| `Ctrl+O` | Open folder |
| `Ctrl+F` | Finalize |
| `F` | Toggle fullscreen |
| `Esc` | Exit fullscreen |

## Supported Formats

- **JPEG**: `.jpg`, `.jpeg`
- **RAW**: `.nef`, `.cr2`, `.cr3`, `.arw`, `.orf`, `.rw2`, `.dng`, `.raf`

## Requirements

- Windows 10 (19041+) or Windows 11
- .NET 9 Runtime
- Windows App SDK 1.6

## Building from Source

```bash
dotnet build src/FastImageSift/FastImageSift.csproj
dotnet run --project src/FastImageSift/FastImageSift.csproj
```

## Tech Stack

- **WinUI 3** (Windows App SDK 1.6) - Modern Windows UI
- **NetVips** - High-performance JPEG decoding with shrink-on-load
- **Magick.NET** - RAW format support (NEF, CR2, CR3, ARW, etc.)
- **CommunityToolkit.Mvvm** - MVVM architecture

## Authors

- **Ahmad** ([@Astrobubu](https://github.com/Astrobubu)) - Creator & Developer
- **Claude** (Anthropic) - AI pair programmer

## License

MIT
