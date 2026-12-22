# Third-party components

KDS Image Viewer dynamically loads libvips 8.18.7 via its C API. The upstream libvips project is licensed under LGPL-2.1-or-later.

- Source: https://github.com/libvips/libvips/tree/v8.18.7
- Windows build recipes and dependency sources/licensing: https://github.com/libvips/build-win64-mxe
- Exact upstream release: https://github.com/libvips/build-win64-mxe/releases/tag/v8.18.7
- Exact runtime asset: https://github.com/libvips/build-win64-mxe/releases/download/v8.18.7/vips-dev-x64-all-8.18.7.zip
- SHA-256: `78E56BA30C267BA32FF965200534BD5721364CADBEAD8C4D595E44B58DFEFF15`

The public online setup downloads the original upstream asset directly. It verifies the digest and extracts DLLs and upstream license/version documentation to the installation directory. The DLLs remain separate and replaceable; the MIT license on the application does not relicense them. See the upstream archive's LICENSE, README.md and versions.json and upstream sources for individual dependencies and terms.

The original upstream archive is unmodified. The build script can create local offline and portable builds; those packages bundle third-party DLLs and are not the public release distribution. Anyone redistributing bundled builds is responsible for satisfying the applicable third-party license and corresponding-source requirements.

Microsoft .NET Framework and Windows Forms are supplied by Windows under Microsoft's applicable terms and are not bundled.
