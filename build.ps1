param([switch]$Installer, [switch]$Test, [switch]$Compare, [switch]$Package,
    [string]$SigningThumbprint, [string]$TimestampUrl)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (($SigningThumbprint -or $TimestampUrl) -and !($Installer -or $Package)) {
        throw 'Use -Installer or -Package when signing a release.'
    }
    New-Item -ItemType Directory -Path bin -Force | Out-Null
    python desktop\connect.py
    if ($LASTEXITCODE) { throw 'Could not connect the UI export.' }
    & .\desktop\compile.ps1
    $exe = Join-Path $PSScriptRoot 'bin\FocusMode.exe'
    $built = Join-Path $PSScriptRoot 'bin\release\FocusMode.exe'
    if (Test-Path -LiteralPath $exe) {
        $old = Join-Path $PSScriptRoot ('bin\previous-' + [Guid]::NewGuid().ToString('N') + '.exe')
        try { [IO.File]::Replace($built, $exe, $old) }
        catch {
            if (!(Test-Path -LiteralPath $built)) { throw }
            Write-Warning "Could not replace $exe. Using $built instead. $_"
            $exe = $built
        }
        if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -ErrorAction SilentlyContinue }
    } else { Move-Item -LiteralPath $built -Destination $exe }
    if ($Test -or $Compare) {
        New-Item -ItemType Directory -Path bin\check -Force | Out-Null
        $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
        & $compiler /nologo /define:FIXTURE /target:winexe /out:bin\check\WindowFixture.exe desktop\WindowFixture.cs
        if ($LASTEXITCODE) { throw 'Test fixture failed to build.' }
        & .\desktop\compile.ps1 -Test
        $prior = $env:FOCUS_COMPARE
        $priorArguments = $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
        try {
            $env:FOCUS_COMPARE = [int]$Compare.IsPresent
            # Keep hidden WebView tests and screenshot captures on the same software renderer.
            $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "$priorArguments --disable-gpu --disable-partial-raster --disable-lcd-text --run-all-compositor-stages-before-draw"
            $proc = Start-Process -FilePath .\bin\check\Integration.exe -PassThru -WindowStyle Hidden -RedirectStandardOutput bin\out.log -RedirectStandardError bin\err.log
            if (!$proc.WaitForExit(340000)) {
                Stop-Process -InputObject $proc
                throw 'Integration tests timed out'
            }
            Get-Content bin\out.log,bin\err.log
            if ($proc.ExitCode) { throw 'Integration check failed' }
        } finally {
            $env:FOCUS_COMPARE = $prior
            $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $priorArguments
        }
        if ($Compare) {
            & $compiler /nologo /define:PIXEL_CHECK /target:exe /out:bin\check\PixelCheck.exe /r:System.Drawing.dll desktop\PixelCheck.cs
            if ($LASTEXITCODE) { throw 'Could not build the screenshot checker.' }
            & .\bin\check\PixelCheck.exe
            if ($LASTEXITCODE) { throw 'UI comparison failed.' }
        }
    }
    if ($Installer -or $Package) {
        if ($exe -ne (Join-Path $PSScriptRoot 'bin\FocusMode.exe')) { throw 'Close the running app before packaging.' }
        & .\installer\build.ps1 -Test -SigningThumbprint $SigningThumbprint -TimestampUrl $TimestampUrl
    }
    if ($Package) {
        Compress-Archive -LiteralPath $exe,.\README.md,.\LICENSE,.\PRIVACY.md -DestinationPath .\FocusMode-Windows.zip -Force
    }
} finally { Pop-Location }
