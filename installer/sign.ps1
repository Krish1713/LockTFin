# Sign only when the developer explicitly specifies both options.
if ($SigningThumbprint -or $TimestampUrl) {
    $SigningThumbprint = $SigningThumbprint -replace '\s',''
    if ($SigningThumbprint -notmatch '^[a-fA-F0-9]{40}$' -or $TimestampUrl -notmatch '^https?://\S+$') {
        throw 'Supply a certificate thumbprint and an RFC 3161 timestamp URL together.'
    }
    $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SigningThumbprint" -ErrorAction SilentlyContinue
    if (!$cert -or !$cert.HasPrivateKey -or $cert.NotAfter -le (Get-Date)) { throw 'No usable signing certificate found for this Windows user.' }
    $sdk = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
    $tool = Get-ChildItem -Path "$sdk\*\x64\signtool.exe" | Sort-Object FullName -Descending | Select-Object -First 1
    if (!$tool) { throw 'Install the Windows SDK signing tools first.' }
}
function Invoke-ReleaseSigning([string]$File) {
    if (!$SigningThumbprint) { return }
    & $tool.FullName sign /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $File
    if ($LASTEXITCODE) { throw "Signing or timestamping failed for $File" }
    & $tool.FullName verify /pa /tw $File
    if ($LASTEXITCODE) { throw "Signature verification failed for $File" }
}
