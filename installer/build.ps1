param([switch]$Test, [string]$SigningThumbprint, [string]$TimestampUrl)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\sign.ps1"
New-Item -ItemType Directory -Force -Path bin\setup,bin\site | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$common = @('/nologo','/warnaserror+','/platform:anycpu','/optimize+','/codepage:65001','/win32manifest:app.manifest',
    '/win32icon:bin\LockTFIn.ico','/r:Microsoft.CSharp.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
$sources = @('desktop\Product.cs','installer\Install.cs','installer\Setup.cs','installer\Tests.cs')
& $compiler @common '/define:SETUP;MAINTENANCE' /target:winexe /out:bin\setup\Uninstall.exe @sources
if ($LASTEXITCODE) { throw 'Uninstaller compilation failed.' }
Invoke-ReleaseSigning 'bin\FocusMode.exe'
Invoke-ReleaseSigning 'bin\setup\Uninstall.exe'
$payload = @('/resource:bin\FocusMode.exe,FocusMode.exe','/resource:bin\setup\Uninstall.exe,Uninstall.exe')
& $compiler @common @payload /define:SETUP /target:winexe /out:bin\setup\LockTFIn-Setup.exe @sources
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
Invoke-ReleaseSigning 'bin\setup\LockTFIn-Setup.exe'
if ($Test) {
    & $compiler @common @payload '/define:SETUP;SETUP_TEST' /target:exe /out:bin\setup\Tests.exe @sources
    if ($LASTEXITCODE) { throw 'Setup tests failed to compile.' }
    $run = Start-Process -FilePath .\bin\setup\Tests.exe -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput bin\setup\out.log -RedirectStandardError bin\setup\err.log
    Get-Content bin\setup\out.log,bin\setup\err.log
    if ($run.ExitCode) { throw 'Setup tests failed.' }
}
Copy-Item -LiteralPath bin\setup\LockTFIn-Setup.exe,bin\LockTFIn.ico -Destination . -Force
Copy-Item -LiteralPath website.html -Destination bin\site\index.html -Force
Copy-Item -LiteralPath LockTFIn-Setup.exe,LockTFIn.ico,LockTFIn.png -Destination bin\site -Force
Compress-Archive -LiteralPath bin\site\index.html,bin\site\LockTFIn-Setup.exe,bin\site\LockTFIn.ico,bin\site\LockTFIn.png -DestinationPath LockTFIn-Website.zip -Force
python installer\verify.py
if ($LASTEXITCODE) { throw 'Website archive verification failed.' }
Write-Output 'Built LockTFIn-Setup.exe and LockTFIn-Website.zip'
