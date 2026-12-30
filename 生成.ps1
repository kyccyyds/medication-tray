[CmdletBinding()]
param(
    [string]$OutputName
)

$ErrorActionPreference = 'Stop'

$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compilerPath = Join-Path $frameworkPath 'csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) {
    throw "The Windows .NET Framework C# compiler was not found at $compilerPath"
}

$defaultAppName = -join ([char[]]@(0x5403, 0x836F, 0x8BB0, 0x5F55))
$appName = if ([string]::IsNullOrWhiteSpace($OutputName)) { $defaultAppName } else { $OutputName.Trim() }
if ($appName.EndsWith('.exe', [System.StringComparison]::OrdinalIgnoreCase)) {
    $appName = $appName.Substring(0, $appName.Length - 4)
}
$outputPath = Join-Path $PSScriptRoot "$appName.exe"
$iconPath = Join-Path $PSScriptRoot 'app.ico'
$manifestPath = Join-Path $PSScriptRoot 'app.manifest'
$configPath = Join-Path $PSScriptRoot 'app.config'
$sourceFiles = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name)
if ($sourceFiles.Count -eq 0) {
    throw "No C# source files were found in $PSScriptRoot"
}

$compilerArguments = @(
    '/nologo'
    '/noconfig'
    '/langversion:5'
    '/platform:anycpu'
    '/target:winexe'
    '/optimize+'
    '/codepage:65001'
    "/out:$outputPath"
    "/win32icon:$iconPath"
    "/win32manifest:$manifestPath"
)
$assemblyNames = @(
    'System.dll'
    'System.Core.dll'
    'System.Drawing.dll'
    'System.Runtime.Serialization.dll'
    'System.Windows.Forms.dll'
    'System.Xml.dll'
)
$compilerArguments += $assemblyNames | ForEach-Object { "/reference:$(Join-Path $frameworkPath $_)" }
$compilerArguments += $sourceFiles | ForEach-Object FullName

& $compilerPath @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with compiler exit code $LASTEXITCODE"
}

Copy-Item -LiteralPath $configPath -Destination "$outputPath.config" -Force
Write-Output $outputPath
