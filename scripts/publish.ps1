# Pawse release build: publish, zip, checksum.
# Run from the repo root on Windows:  powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
$ErrorActionPreference = "Stop"

dotnet publish src\Pawse.App -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
if ($LASTEXITCODE -ne 0) { throw "Pawse publish failed." }

New-Item -ItemType Directory -Force dist | Out-Null
Compress-Archive -Path publish\Pawse.exe -DestinationPath dist\Pawse-win-x64.zip -Force

# Test the exact archive in an empty directory, away from the build's DLLs.
$probeDir = Join-Path $env:TEMP ("Pawse-test-" + [guid]::NewGuid())
Expand-Archive -LiteralPath dist\Pawse-win-x64.zip -DestinationPath $probeDir
$probeExe = Join-Path $probeDir 'Pawse.exe'
$probe = Start-Process -FilePath $probeExe -ArgumentList '--smoke-test' -WorkingDirectory $probeDir -WindowStyle Hidden -PassThru
if (!$probe.WaitForExit(30000)) {
    $probe.Kill()
    throw "Pawse startup timed out."
}
if ($probe.ExitCode -ne 0) { throw "Pawse startup failed with exit code $($probe.ExitCode)." }
Remove-Item -LiteralPath $probeExe
Remove-Item -LiteralPath $probeDir
Write-Host "Verified WPF startup from the extracted ZIP."

$hash = (Get-FileHash dist\Pawse-win-x64.zip -Algorithm SHA256).Hash.ToLower()
"$hash  Pawse-win-x64.zip" | Set-Content dist\SHA256SUMS.txt
Write-Host "dist\Pawse-win-x64.zip"
Write-Host "SHA256: $hash"
Write-Host "Attach both files to the GitHub Release."
