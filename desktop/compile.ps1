param([switch]$Test)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /target:exe /r:System.Drawing.dll /out:bin\Brand.exe installer\Brand.cs
if ($LASTEXITCODE) { throw 'Icon generator failed to build.' }
& .\bin\Brand.exe
if ($LASTEXITCODE) { throw 'Icon generation failed.' }
$options = @('/win32icon:bin\LockTFIn.ico','/resource:bin\desktop.html,desktop.html','/nologo','/platform:anycpu','/optimize+','/warnaserror+','/utf8output','/win32manifest:app.manifest',
    '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll')
foreach($name in 'Microsoft.Web.WebView2.Core.dll','x86.dll','x64.dll','arm64.dll') {
    $options += "/resource:desktop\sdk\$name,$name"
    if ($name.StartsWith("Microsoft.")) { $options += "/r:desktop\sdk\$name" }
}
if ($Test) { $options += '/resource:bin\reference.html,original.html','/define:TEST','/target:exe','/out:bin\check\Integration.exe' }
else {
    New-Item -ItemType Directory -Force -Path bin\release | Out-Null
    $options += '/target:winexe','/out:bin\release\FocusMode.exe'
}
& $compiler @options desktop\*.cs Discovery.cs Focus.cs
if ($LASTEXITCODE) { throw 'Build failed' }




