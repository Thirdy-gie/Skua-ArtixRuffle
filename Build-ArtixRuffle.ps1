[CmdletBinding()]
param(
    [switch]$RebuildSwf,
    [string]$Configuration = "Release",
    [string]$Platform = "x64"
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

if ($RebuildSwf) {
    $mxmlc = $null
    if ($env:FLEX_HOME) {
        $mxmlc = Join-Path $env:FLEX_HOME "bin\mxmlc.bat"
    } else {
        $cmd = Get-Command mxmlc -ErrorAction SilentlyContinue
        if ($cmd) { $mxmlc = $cmd.Source }
    }
    if (-not $mxmlc -or -not (Test-Path $mxmlc)) {
        throw "Apache Flex mxmlc not found. Set FLEX_HOME (and JAVA_HOME) or omit -RebuildSwf to use the prebuilt skua.swf."
    }
    $src = Join-Path $repoRoot "Skua.AS3\skua\src"
    $main = Join-Path $src "skua\Main.as"
    $out = Join-Path $repoRoot "Skua.AS3\skua\bin\skua.swf"
    New-Item -ItemType Directory -Path (Split-Path $out) -Force | Out-Null

    Write-Host "Compiling skua.swf..." -ForegroundColor Cyan
    & $mxmlc -source-path $src -default-size 958 550 -output $out $main -target-player 28.0 -optimize
    if ($LASTEXITCODE -ne 0) { throw "mxmlc failed with exit code $LASTEXITCODE" }
}

$csproj = Join-Path $repoRoot "Skua.App.WPF\Skua.App.WPF.csproj"
Write-Host "Building Skua.App.WPF ($Configuration | $Platform)..." -ForegroundColor Cyan
dotnet build $csproj -c $Configuration -p:Platform=$Platform -p:RuntimeIdentifiers=
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

$outDir = Join-Path $repoRoot "Build\$Platform"
Write-Host "Build complete! Output directory: $outDir" -ForegroundColor Green
