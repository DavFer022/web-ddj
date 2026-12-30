[CmdletBinding()]
param(
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$CacheDir = Join-Path $RepoRoot ".deploy\cache"
$PgDir = Join-Path $CacheDir "pgsql"
$PgZip = Join-Path $CacheDir "postgresql-18.1-1-windows-x64-binaries.zip"
$PgUrl = "https://get.enterprisedb.com/postgresql/postgresql-18.1-1-windows-x64-binaries.zip"
$WebView2Installer = Join-Path $CacheDir "MicrosoftEdgeWebView2RuntimeInstallerX64.exe"
$WebView2Url = "https://go.microsoft.com/fwlink/?linkid=2124701"

New-Item -ItemType Directory -Force -Path $CacheDir | Out-Null

function Test-PgReady {
    return (Test-Path (Join-Path $PgDir "bin\initdb.exe")) -and
           (Test-Path (Join-Path $PgDir "bin\pg_ctl.exe")) -and
           (Test-Path (Join-Path $PgDir "bin\pg_dump.exe")) -and
           (Test-Path (Join-Path $PgDir "bin\postgres.exe")) -and
           (Test-Path (Join-Path $PgDir "share\postgresql.conf.sample"))
}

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

if ($Force -or -not (Test-PgReady)) {
    if ($Force -or -not (Test-Path $PgZip)) {
        Write-Host "Descargando PostgreSQL 18.1 portable (~335 MB)..."
        Invoke-WebRequest -Uri $PgUrl -OutFile $PgZip -UseBasicParsing
    }

    Write-Host "Extrayendo PostgreSQL portable (solo bin, lib y share)..."
    $extract = Join-Path $CacheDir "_pg_extract"
    if (Test-Path $extract) { Remove-Item -Recurse -Force $extract }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($PgZip, $extract)

    $source = Join-Path $extract "pgsql"
    if (-not (Test-Path $source)) {
        throw "El archivo ZIP de PostgreSQL no contiene la carpeta 'pgsql'."
    }

    if (Test-Path $PgDir) { Remove-Item -Recurse -Force $PgDir }
    New-Item -ItemType Directory -Force -Path $PgDir | Out-Null
    foreach ($folder in @("bin", "lib", "share")) {
        Move-Item -Path (Join-Path $source $folder) -Destination (Join-Path $PgDir $folder)
    }
    Remove-Item -Recurse -Force $extract

    if (-not (Test-PgReady)) {
        throw "La extracción de PostgreSQL quedó incompleta en $PgDir."
    }
    Write-Host "PostgreSQL portable listo en $PgDir"
} else {
    Write-Host "PostgreSQL portable ya está en caché: $PgDir"
}

if ($Force -or -not (Test-Path $WebView2Installer)) {
    Write-Host "Descargando instalador offline de Microsoft Edge WebView2 Runtime..."
    Invoke-WebRequest -Uri $WebView2Url -OutFile $WebView2Installer -UseBasicParsing
} else {
    Write-Host "Instalador de WebView2 ya está en caché: $WebView2Installer"
}

$iscc = Find-Iscc
if (-not $iscc) {
    $winget = Get-Command winget.exe -ErrorAction SilentlyContinue
    if (-not $winget) {
        throw "Inno Setup 6 no está instalado y winget no está disponible. Instálalo manualmente desde https://jrsoftware.org/isdl.php y vuelve a ejecutar este script."
    }

    Write-Host "Inno Setup 6 no está instalado; instalando con winget..."
    & winget install --id JRSoftware.InnoSetup --exact --scope user --silent --accept-package-agreements --accept-source-agreements
    $iscc = Find-Iscc
    if (-not $iscc) {
        & winget install --id JRSoftware.InnoSetup --exact --silent --accept-package-agreements --accept-source-agreements
        $iscc = Find-Iscc
    }
    if (-not $iscc) {
        throw "No se encontró ISCC.exe después de instalar Inno Setup. Instálalo manualmente desde https://jrsoftware.org/isdl.php."
    }
}

Write-Host ""
Write-Host "Entorno de despliegue listo:"
Write-Host "  PostgreSQL portable : $PgDir"
Write-Host "  Instalador WebView2 : $WebView2Installer"
Write-Host "  Inno Setup (ISCC)   : $iscc"
Write-Host "Siguiente paso: deploy\publish.ps1"
