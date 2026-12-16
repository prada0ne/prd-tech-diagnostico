<#
.SYNOPSIS
    Compila e executa os testes unitários do PRD Tech Diagnóstico usando apenas csc.exe nativo do Windows.
#>
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$srcDir = Join-Path $root "src"
$testsDir = Join-Path $root "tests"
$assetsDir = Join-Path $root "assets"

$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$logoPng = Join-Path $assetsDir "prd-logo.png"
$outTestExe = Join-Path $env:TEMP "PRDTechDiagnostico_UnitTests.exe"

$csFiles = @(
    (Join-Path $srcDir "Models.cs"),
    (Join-Path $srcDir "Analyzer.cs"),
    (Join-Path $srcDir "ReportExporter.cs"),
    (Join-Path $testsDir "UnitTests.cs")
)

$argsList = @(
    "/nologo",
    "/utf8output",
    "/codepage:65001",
    "/target:exe",
    "/platform:x64",
    "/out:$outTestExe",
    "/resource:$logoPng,PRDTech.prd-logo.png",
    "/r:$fw\System.Core.dll",
    "/r:$fw\System.IO.Compression.dll",
    "/r:$fw\System.IO.Compression.FileSystem.dll",
    "/r:$fw\System.Web.Extensions.dll"
) + $csFiles

Write-Output "Compilando suíte de testes unitários..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Falha ao compilar testes unitários (exit code $LASTEXITCODE)."
}

Write-Output "Executando testes..."
& $outTestExe
$exitCode = $LASTEXITCODE
Remove-Item -LiteralPath $outTestExe -Force -ErrorAction SilentlyContinue

if ($exitCode -ne 0) {
    throw "Testes unitários falharam (exit code $exitCode)."
}
