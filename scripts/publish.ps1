# Pawse release build: publish, zip, checksum.
# Run from the repo root on Windows:  powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
$ErrorActionPreference = "Stop"

dotnet publish src\Pawse.App -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish

New-Item -ItemType Directory -Force dist | Out-Null
Compress-Archive -Path publish\Pawse.exe -DestinationPath dist\Pawse-win-x64.zip -Force

$hash = (Get-FileHash dist\Pawse-win-x64.zip -Algorithm SHA256).Hash.ToLower()
"$hash  Pawse-win-x64.zip" | Set-Content dist\SHA256SUMS.txt
Write-Host "dist\Pawse-win-x64.zip"
Write-Host "SHA256: $hash"
Write-Host "Attach both files to the GitHub Release."
