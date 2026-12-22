KDS IMAGE VIEWER 2.0.0
Kiely Drone Service | Windows x64

WHAT IT IS
A simple native Windows photo viewer built for large aerial images, drone
orthomosaics, TIFF, BigTIFF, GeoTIFF, JPEG and PNG files. It is designed to
display very large images by reading regions as needed rather than loading
the entire full-resolution image at once. It does not edit your images.

INSTALL
Run KDS-Image-Viewer-2.0.0-Setup.exe on Windows 10/11 x64 with .NET
Framework 4.8 or later. The public installer requires internet to download
the verified libvips decoder once. No internet is required for viewing local
images afterward. The setup does not change your default photo viewer.
This release is unsigned. Verify the source and SHA-256 before running it.

QUICK START
Open               Click Open, press Ctrl+O, or drag an image into the viewer.
Zoom               Scroll the mouse wheel; click + or -.
Exact zoom          Type a percentage in the zoom box and press Enter.
Zoom presets        Open the dropdown and select the desired percentage.
Pan                Click and drag the image.
Fit                Click Fit or press F.
Actual size         Click 100% or press 0.
Pixels              At 100% or higher, inspect original pixels without
                    smooth interpolation. Toggle off for smooth viewing.
Full screen         Click Full screen or press F11. Escape exits full screen.
Double click        Toggle fit and native-size zoom.

WHAT TO EXPECT
When panning and zooming, a lower-resolution image may temporarily appear
while the detailed region loads. It should sharpen as decoding completes.
Very large JPEGs can take longer on their first detailed view and may use
temporary disk space. TIFFs with tiled overviews generally open faster.
Zooming beyond 100% enlarges existing pixels; it cannot recover detail
that was never captured. Black or transparent no-data areas may genuinely
exist in the original image.

GeoTIFF images are displayed as raster pixels. The GeoTIFF status label
recognizes embedded georeferencing; no coordinates, reprojection or GIS
analysis tools are provided. Some unusual multiband or non-photographic
rasters need a specialist renderer. Image files are not modified.

TROUBLESHOOTING
If a file will not open, confirm that it is a supported valid image and
you have available disk space. Try a tiled BigTIFF with overviews if your
mapping software offers that output. For bugs, report file dimensions,
format, compression, Windows version and exact error; do not share private
map data without permission.

LICENSE
KDS Image Viewer application source code is MIT-licensed. The libvips
runtime has separate licenses; see LICENSE and THIRD-PARTY-NOTICES.md.
