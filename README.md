# KDS Image Viewer

**A native Windows image viewer for files that are too large for ordinary photo viewers.**

KDS Image Viewer is developed by Kiely Drone Service for viewing high-resolution drone maps, aerial imagery, orthomosaics and photographs. It focuses on one job: open, view and zoom without loading an entire multi-gigabyte image into memory at once.

## What it supports

- TIFF, BigTIFF and GeoTIFF, including tiled imagery and available overview levels.
- Large JPEGs and PNGs; typical RGB, grayscale and RGBA imagery.
- Mouse-centered zoom, smooth panning, fit to window, native 100%, full screen and editable zoom from 0.01% to 1600%.
- A low-resolution preview remains visible while full-resolution sections load. Optional Pixels mode shows source pixels at inspection zooms.
- Read-only image viewing; no GIS editing, reprojection, automatic sharpening or image modification.

GeoTIFF georeferencing is recognized when present. This is an image viewer, not a GIS application.

## Install

Windows 10 or 11, x64, with the Windows .NET Framework 4.8 or later. Obtain the **KDS-Image-Viewer-2.0.0-Setup.exe** from the project's release downloads. The public setup downloads a pinned, SHA-256-verified libvips runtime directly from its upstream GitHub release. After installation the viewer operates offline; no account, subscription, Docker or Python is required.

Setup installs under your Windows user account and makes KDS Image Viewer available in Open with, without changing your default viewer. The installer is unsigned; check the release's SHA-256 checksum and trusted download location before running.

## Use

Open a file with Open or Ctrl+O, or drag it into the window. Scroll to zoom and drag to pan. Select a zoom preset or type an exact percentage and press Enter. Use Fit, 100%, Pixels or Full screen as needed. See [User manual](USER-MANUAL.txt) for controls and limitations.

## Large-image testing

The 1.0.12 rendering implementation promoted to 2.0.0 was tested with real 3.43 GiB, 2.67 GiB and 2.23 GiB TIFF imagery, large JPEGs near 1 GiB, and synthetic sparse BigTIFFs up to 10 GiB. The sparse tests exercise 64-bit file offsets rather than representing real-world decode throughput. Actual speed depends on image format, compression, dimensions, available overviews, disk and hardware. Large JPEGs may require temporary disk space. No absolute file-size guarantee is implied.

## Build from source

On x64 Windows, run `powershell -ExecutionPolicy Bypass -File .\Build.ps1` from the source directory. The script uses the Windows .NET Framework compiler, pins and verifies the upstream decoder archive, compiles viewer and installer, and verifies an isolated extracted package. It also creates an offline installer and portable package for local use; review the dependency licenses before redistributing these bundled builds.

Run `powershell -ExecutionPolicy Bypass -File .\Run-SmokeTest.ps1` after building to test exact zoom, presets, native RGB and preview coverage on a synthetic image.

## License

The KDS application code and accompanying documentation are released under the [MIT License](LICENSE). The KDS name and artwork identify the original project; do not imply endorsement. The separately supplied libvips runtime and its dependencies retain their own licenses. See [Third-party notices](THIRD-PARTY-NOTICES.md).

Please report reproducible bugs through repository issues. Include Windows version, dimensions, file format and compression if known; do not upload confidential imagery.
