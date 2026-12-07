# Builds Release and zips a Thunderstore-ready package into dist\
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
dotnet build "$root\ShardOfCorruption.sln" -c Release
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$manifest = Get-Content "$root\thunderstore\manifest.json" | ConvertFrom-Json
$stage = Join-Path $root "dist\stage"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\plugins" | Out-Null

Copy-Item "$root\thunderstore\manifest.json", "$root\thunderstore\README.md" $stage
if (Test-Path "$root\thunderstore\icon.png") { Copy-Item "$root\thunderstore\icon.png" $stage }
else { Write-Warning "thunderstore\icon.png missing (Thunderstore requires a 256x256 PNG)" }
Copy-Item "$root\src\bin\Release\ShardOfCorruption.dll" "$stage\plugins"

$zip = Join-Path $root "dist\$($manifest.name)-$($manifest.version_number).zip"
Remove-Item $zip -ErrorAction SilentlyContinue
# Build the zip by hand so entries use forward slashes (Compress-Archive on PS 5.1 writes backslashes)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        $entry = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Package: $zip"
