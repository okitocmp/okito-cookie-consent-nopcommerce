<#
.SYNOPSIS
  Builds the plugin for every supported nopCommerce version and packs one zip
  for the nopCommerce admin area ("Upload plugin or theme") and marketplace.
.PARAMETER SourceRoot
  Folder with the nopCommerce sources as nop-4.90.x and nop-5.00.x (see README.md).
.EXAMPLE
  .\build.ps1 -SourceRoot C:\tmp\okito-nopcommerce\src
#>
param(
    [string]$SourceRoot = 'C:\tmp\okito-nopcommerce\src'
)

$ErrorActionPreference = 'Stop'
$systemName = 'Widgets.OkitoCookieConsent'
$artifacts = Join-Path $PSScriptRoot 'artifacts'
$project = Join-Path $PSScriptRoot "src\Nop.Plugin.$systemName.csproj"
$version = (Get-Content (Join-Path $PSScriptRoot 'src\plugin.json') -Raw | ConvertFrom-Json).Version
if (([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version -ne $version) {
    throw "The versions in plugin.json ($version) and the project file differ."
}

$items = @()
$files = [ordered]@{}
foreach ($nopVersion in '4.90', '5.00') {
    $source = Get-ChildItem $SourceRoot -Directory -Filter "nop-$nopVersion*" | Sort-Object Name | Select-Object -Last 1
    if (-not $source) { throw "No nopCommerce $nopVersion source in $SourceRoot (see README.md)." }

    Write-Host "Building for nopCommerce $nopVersion with $($source.Name)"
    $output = Join-Path $artifacts "bin\$nopVersion\$systemName"
    if (Test-Path $output) { Remove-Item $output -Recurse -Force }
    dotnet build $project -c Release -v quiet --nologo "-p:NopVersion=$nopVersion" "-p:NopSource=$($source.FullName)\src"
    if ($LASTEXITCODE -ne 0) { throw "The build for nopCommerce $nopVersion failed." }

    # Only the plugin's own files: everything else is part of nopCommerce.
    $views = Get-ChildItem (Join-Path $output 'Views') -Filter '*.cshtml' | ForEach-Object { "Views/$($_.Name)" }
    foreach ($file in @("Nop.Plugin.$systemName.dll", 'plugin.json', 'logo.png') + $views) {
        $files["$nopVersion/$systemName/$file"] = Join-Path $output $file
    }
    $items += [ordered]@{ Type = 'Plugin'; SupportedVersion = $nopVersion; DirectoryPath = "$nopVersion/$systemName/"; SystemName = $systemName }
}

$zipPath = Join-Path $artifacts "okito-cookie-consent-nopcommerce-$version.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath }

# Not Compress-Archive: in Windows PowerShell it writes "\" in entry names,
# and nopCommerce looks for "/".
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
try {
    foreach ($name in $files.Keys) {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $files[$name], $name)
    }

    # Tells nopCommerce which folder belongs to which version.
    $writer = New-Object System.IO.StreamWriter($zip.CreateEntry('uploadedItems.json').Open())
    $writer.Write((ConvertTo-Json $items))
    $writer.Dispose()
}
finally {
    $zip.Dispose()
}

Write-Host "Packed $zipPath"
