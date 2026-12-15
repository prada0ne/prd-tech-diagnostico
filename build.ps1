<#
.SYNOPSIS
    Compila o PRDTechDiagnostico.exe (C# WPF nativo .NET Framework 4.8) com a logo oficial PRD Tech embarcada.
#>
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$srcDir = Join-Path $root "src"
$assetsDir = Join-Path $root "assets"
$distDir = Join-Path $root "dist"

New-Item -ItemType Directory -Path $distDir -Force | Out-Null

$icoPath = Join-Path $assetsDir "prd-tech.ico"
$logoPng = Join-Path $assetsDir "prd-logo.png"
if (-not (Test-Path -LiteralPath $icoPath)) { throw "Icone nao encontrado em: $icoPath" }
if (-not (Test-Path -LiteralPath $logoPng)) { throw "Logo PNG nao encontrada em: $logoPng" }

$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$outExe = Join-Path $distDir "PRDTechDiagnostico.exe"
$manifest = Join-Path $srcDir "app.manifest"

$csFiles = @(
    (Join-Path $srcDir "Models.cs"),
    (Join-Path $srcDir "Collectors.cs"),
    (Join-Path $srcDir "Analyzer.cs"),
    (Join-Path $srcDir "ReportExporter.cs"),
    (Join-Path $srcDir "MainWindow.cs"),
    (Join-Path $srcDir "Program.cs")
)

$argsList = @(
    "/nologo",
    "/utf8output",
    "/codepage:65001",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$outExe",
    "/win32icon:$icoPath",
    "/win32manifest:$manifest",
    "/resource:$logoPng,PRDTech.prd-logo.png",
    "/r:$fw\WPF\PresentationFramework.dll",
    "/r:$fw\WPF\PresentationCore.dll",
    "/r:$fw\WPF\WindowsBase.dll",
    "/r:$fw\System.Xaml.dll",
    "/r:$fw\System.Management.dll",
    "/r:$fw\System.Core.dll",
    "/r:$fw\System.IO.Compression.dll",
    "/r:$fw\System.IO.Compression.FileSystem.dll",
    "/r:$fw\System.Web.Extensions.dll"
) + $csFiles

Write-Output "Compilando PRDTechDiagnostico.exe..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilacao C# (exit code $LASTEXITCODE)."
}

$exeInfo = Get-Item $outExe
Write-Output ("[OK] Compilado com sucesso: {0} ({1} KB)" -f $exeInfo.FullName, [math]::Round($exeInfo.Length / 1KB, 1))
