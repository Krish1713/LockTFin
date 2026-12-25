# Lock TF in | Pre-release checklist

Candidate 1.0.0 · Windows 10 and 11

## Already in this build

- [x] Used the supplied teal padlock for the app, taskbar, tray, installer, Start menu and favicon. The ICO contains ten sizes from 16 to 256 pixels.
- [x] Added product and version metadata to the Windows executables.
- [x] Bundled the app in an offline installer with an editable folder, Browse, a Start menu shortcut and removal on a second run.
- [x] Pointed all three website download buttons to LockTFIn-Setup.exe and retained the confetti animation.
- [x] Documented the runtime requirements and which local data remains after uninstall.

## Publication

- [x] Windows installation tested by the maintainer.
- [x] Added a noncommercial attribution license, privacy policy and public GitHub Issues links.

- **Choose a signing route.** A Windows Authenticode signature identifies the verified publisher and lets Windows check whether the signed file has changed. [Microsoft lists signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options). An unsigned test release can still be shared with clear disclosure. Hosted signing uses its own build integration. New downloads may still trigger [SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation).

### Local certificate workflow

Install the Windows SDK signing tools and set up a trusted code-signing certificate through the issuer. For a certificate available in the current user's Personal store, run these commands from the FocusMode project directory. The thumbprint selects the certificate. It is not a password. Use the timestamp URL supplied by the issuer.

~~~powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Select-Object Subject, Thumbprint, NotAfter, HasPrivateKey

.\build.ps1 -Package -SigningThumbprint "YOUR_CERTIFICATE_THUMBPRINT" -TimestampUrl "YOUR_TIMESTAMP_URL"

Get-AuthenticodeSignature .\bin\FocusMode.exe, .\bin\setup\Uninstall.exe, .\LockTFIn-Setup.exe |
    Select-Object Path, Status, SignerCertificate, TimeStamperCertificate

Get-FileHash .\LockTFIn-Setup.exe -Algorithm SHA256
~~~

The build signs and timestamps the app and uninstaller, embeds them, then signs and verifies the installer using [SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool). Check all three signatures are valid and timestamped before distributing a signed release. Do not rebuild without signing options afterwards. Keep the same verified ZIP for deployment.

## Before sharing a public download

- [ ] **Confirm the name and publisher.** The public brand is Lock TF in. The internal executable is FocusMode.exe, the data folder is FocusMode and the publisher field currently says Lock TF in. Confirm the release number and publisher identity. Check the icon at 16 and 32 pixels in the light and dark taskbars.
- [ ] **Test a real install on clean Windows accounts.** Try Windows 10 and 11 as a standard user. Install to both the default folder and a custom path with spaces. Check Start and Settings > Apps, open the app, enable sign-in startup, sign out and back in, then quit and uninstall. Repeat through the downloaded setup file and through Windows Settings. Confirm that the startup entry and shortcut disappear, unrelated files stay untouched, and a reinstall restores history. Registry writes were unavailable in the development sandbox.
- [ ] **Handle prerequisites.** Test PCs missing .NET Framework 4.8 or the WebView2 Runtime. Add a friendly runtime check and links to Microsoft's installers before broad distribution. The current setup bundles the app only. Check that a restricted PC permits shortcut creation.
- [ ] **Sign the final binaries.** The current build is unsigned. Choose a code-signing identity, sign and timestamp the app and uninstaller before embedding them, then sign the finished setup file. Verify signatures and publish a SHA-256 checksum of the final download. Rebuild the site ZIP using the signed installer.
- [ ] Review third-party notices, WebView2 redistribution terms and rights to supplied assets before distribution.
- [ ] **Publish the site files together.** Extract LockTFIn-Website.zip at the site's public root. Check that index.html, LockTFIn.png, LockTFIn.ico and LockTFIn-Setup.exe are siblings. Confirm HTTPS, executable downloads, cache invalidation and the filename. Click all three download buttons in Edge and Chrome. Compare the downloaded file with the published checksum. A static host that blocks .exe files will need a different download URL.
- [ ] Recheck the privacy policy against actual hosting settings and app behavior with each release.

## Website launch checks

- [ ] Extract the site archive. Publish only its four files at the root of your static host. Do not upload the whole project. Confirm that the home page and direct installer URL both work in a signed-out browser, with no login, redirects to HTML, or broken downloads. Use HTTPS and avoid long-lived caching on the unversioned installer.
- [ ] Use Tab, Shift+Tab and Enter to reach the skip link, navigation, each download, and the Accessibility disclosure. Test Narrator or NVDA, 200% and 400% zoom, high contrast, mobile widths, and reduced motion. Check that text and controls stay readable when scrolling. Run an automated audit and follow with manual testing. Recheck the full download and install flow, including errors.
- [ ] Keep the accessibility statement accurate. The current footer names [WCAG 2.2 AA](https://www.w3.org/TR/WCAG22/) as a goal. No conformance certification is implied. Check the Issues link and list known barriers when available. See [W3C statement guidance](https://www.w3.org/WAI/planning/statements/) and [U.S. DOJ guidance](https://www.ada.gov/resources/web-guidance/). Review applicable obligations for your organization and audiences.
- [ ] The current page has no external tracker, cookies set by its scripts or form submissions. Check the hosting provider for IP logging, analytics, cookies and retention against the published privacy policy. Reassess if adding analytics, embeds, ads or forms.
- [ ] Verify the public installer's hash against the build, check favicon and download filename, and make sure no private keys, development profiles or test logs are web-accessible.

## Before the first update

- [ ] **Plan upgrades.** Setup currently offers removal for an existing installation. Test uninstall followed by reinstall before adding in-place upgrades. Older portable copies are separate. Verify that their startup entries do not conflict.
- [ ] **Refine uninstall.** Consider a separate opt-in to erase local data and remove the temporary uninstaller copy after Windows Settings removal. Keep preservation as the default.
- [ ] **Check accessibility and recovery.** Test keyboard navigation, 125–200% scaling, reduced motion, the tray menu, interrupted sessions, missing recovery keys, sleep and overnight schedules. Include a short emergency-unlock guide with the download.
- [ ] **Add release support.** Provide a changelog, rollback instructions and a versioned release archive.
