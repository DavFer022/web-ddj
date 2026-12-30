[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$CacheDir = Join-Path $RepoRoot ".deploy\cache"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\SistemaDDJ"
$InstallerDir = Join-Path $RepoRoot "artifacts\installer"
$Project = Join-Path $RepoRoot "src\SistemaDDJ.Desktop\SistemaDDJ.Desktop.csproj"
$PgDir = Join-Path $CacheDir "pgsql"
$WebView2Installer = Join-Path $CacheDir "MicrosoftEdgeWebView2RuntimeInstallerX64.exe"

function Find-Iscc {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $candidates = @()
    if ($env:LOCALAPPDATA) { $candidates += (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe") }
    if (${env:ProgramFiles(x86)}) { $candidates += (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe") }
    if ($env:ProgramFiles) { $candidates += (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe") }
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) { return $candidate }
    }
    return $null
}

$needsPrepare = (-not (Test-Path (Join-Path $PgDir "bin\initdb.exe"))) -or (-not (Test-Path $WebView2Installer))
if (-not $SkipInstaller -and -not (Find-Iscc)) { $needsPrepare = $true }
if ($needsPrepare) {
    Write-Host "Faltan recursos de despliegue; ejecutando deploy\prepare.ps1..."
    & (Join-Path $PSScriptRoot "prepare.ps1")
}

$version = (& dotnet msbuild $Project -getProperty:Version -nologo).Trim()
if (-not $version) { $version = "1.0.0" }
Write-Host "Versión a publicar: $version"

if (Test-Path $PublishDir) { Remove-Item -Recurse -Force $PublishDir }
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null

Write-Host "Publicando aplicación autónoma win-x64 ($Configuration)..."
& dotnet publish $Project -c $Configuration -r win-x64 --self-contained true `
    -p:DebugType=None -p:DebugSymbols=false -o $PublishDir --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló con código $LASTEXITCODE." }

Write-Host "Copiando PostgreSQL portable y requisitos offline..."
Copy-Item -Recurse -Force $PgDir (Join-Path $PublishDir "pgsql")
$prereqsDir = Join-Path $PublishDir "prereqs"
New-Item -ItemType Directory -Force -Path $prereqsDir | Out-Null
Copy-Item -Force $WebView2Installer (Join-Path $prereqsDir "MicrosoftEdgeWebView2RuntimeInstallerX64.exe")

$required = @(
    (Join-Path $PublishDir "SistemaDDJ.exe"),
    (Join-Path $PublishDir "SistemaDDJ.staticwebassets.endpoints.json"),
    (Join-Path $PublishDir "wwwroot"),
    (Join-Path $PublishDir "pgsql\bin\initdb.exe"),
    (Join-Path $prereqsDir "MicrosoftEdgeWebView2RuntimeInstallerX64.exe")
)
foreach ($path in $required) {
    if (-not (Test-Path $path)) { throw "La publicación quedó incompleta: falta $path" }
}
Write-Host "Publicación lista en $PublishDir"

if ($SkipInstaller) {
    Write-Host "Instalador omitido (-SkipInstaller)."
    exit 0
}

$iscc = Find-Iscc
if (-not $iscc) { throw "No se encontró ISCC.exe (Inno Setup 6)." }

New-Item -ItemType Directory -Force -Path $InstallerDir | Out-Null
$iss = Join-Path $PSScriptRoot "installer\SistemaDDJ.iss"
Write-Host "Generando instalador con Inno Setup..."
& $iscc "/DAppVersion=$version" "/O$InstallerDir" $iss
if ($LASTEXITCODE -ne 0) { throw "ISCC falló con código $LASTEXITCODE." }

$installer = Join-Path $InstallerDir "SistemaDDJ-Setup-$version.exe"
if (-not (Test-Path $installer)) { throw "No se generó el instalador esperado: $installer" }

$sizeMb = [Math]::Round((Get-Item $installer).Length / 1MB, 1)
Write-Host ""
Write-Host "Instalador listo: $installer ($sizeMb MB)"
