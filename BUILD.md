# Build FocusMode

From this directory on Windows with .NET Framework 4.8, Python 3, PowerShell and WebView2 installed, run `./build.ps1 -Test -Compare -Package`. The executable goes to bin/FocusMode.exe and the ZIP includes the README.

121826NewUI/index.html is the read-only design source. desktop/connect.py verifies its script anchors and substitutes only the brand SVG before the script. Both the comparison reference and production page use the same embedded LockTFIn.png. The old NewUI and legacy WPF sources are excluded. The generated bin/desktop.html embeds the desktop modules and ships in the executable.

- bridge.js integrates native discovery, saved selections and the frame. controls.js supplies window controls.
- schedule.js tracks fixed deadlines and daily history. The export supplies the timeline, calendar, statistics and confetti.
- protection.js adds Hardcore settings, consent, recovery and weekly milestones using the exported styles.
- Desktop.cs hosts WebView2 and saves the local snapshot atomically. Background.cs handles the tray, sign-in preference, key generation, fixed Hardcore rules and native exception expiry. It runs in the desktop process while the window is hidden. Focus.cs enforces selected filenames. Frame.cs handles the borderless window. Discovery.cs holds the catalog.

Before the first build, download the Microsoft.Web.WebView2 packages from NuGet. Extract lib/net45/Microsoft.Web.WebView2.Core.dll from [1.0.864.35](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.864.35) to desktop/sdk/. From [1.0.3650.58](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3650.58), copy runtimes/win-ARCH/native/WebView2Loader.dll for each architecture to desktop/sdk/ARCH.dll. Review the included Microsoft license and notices. These development dependencies are excluded from Git. The SDK folder contains Microsoft.Web.WebView2.Core 1.0.864.35 and the x86, x64 and ARM64 WebView2 loaders 1.0.3650.58. Keep the managed assembly filename and the architecture names of the loaders.

Integration tests use bin/check/profile, skip sign-in registration and restrict window enforcement to WindowFixture.exe. The comparison suite uses fixed local time, matching sample selections and reduced motion. It compares Focus, Selection, Statistics and Clock at the nine sizes in 121826NewUI/DESIGN-MANIFEST.json. Generated pages, test profiles, screenshots and fixtures belong under bin and are excluded from the release ZIP. The screenshot checker allows a one-level RGB rounding difference on at most 0.01% of pixels per frame. Size changes and larger differences fail the build.

## Windows installer and static website

Run ./build.ps1 -Installer for the app, installer, isolated setup tests and website. Run ./build.ps1 -Test -Package to include desktop integration checks and the standalone ZIP. Run from the project root. Keep the offline payload and the release site together when producing a release.

The native setup is a per-user .NET Framework WinForms application. The build compiles Uninstall.exe first and embeds it alongside FocusMode.exe in LockTFIn-Setup.exe. desktop/Product.cs defines the product version. installer/Brand.cs renders the supplied website mark at Windows icon sizes. installer/Install.cs handles the per-user uninstall registration, file ownership checks, matching login entry and Start menu shortcut. Setup tests substitute an in-memory registration and a temporary Start menu directory. They do not install a live copy.

website.html is the site source. The build stages index.html, LockTFIn.png, LockTFIn.ico and LockTFIn-Setup.exe under bin/site and produces LockTFIn-Website.zip. No upload or publication is performed. See RELEASE-CHECKLIST.md before distribution.


## Optional Windows signing

By default no certificate is required and all downloads are unsigned. The setup pipeline supports a Windows Current User certificate with an accessible private key and an RFC 3161 timestamp URL. See RELEASE-CHECKLIST.md for commands. Never commit credentials or a private key. Hosted signing systems have their own integrations.


## Deploy the download site

Import Krish1713/LockTFin into Vercel with the repository root and Other preset. Leave overrides off. vercel.json runs node build-site.mjs and serves only dist/. No environment variables or Windows compiler are needed. Keep the policy disclosure in website.html synchronized with PRIVACY.md. For each Windows release, commit the verified installer and icons with the site. Check the deployed download against Get-FileHash .\LockTFIn-Setup.exe -Algorithm SHA256.
