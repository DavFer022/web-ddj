# Desktop deployment: offline installer with bundled PostgreSQL and safe updates

Objective: prepare the repository and local build environment for a single-icon Windows desktop deployment (self-contained .NET, bundled portable PostgreSQL, WebView2 window, automatic ordered migrations, data separated from program files, backup before migration) and document the step-by-step build/install/update flow. Branch: `feature/despliegue` from `main` (`cce7f3b`). Delivery: `ask-on-risk`; no commit or push without explicit confirmation.
Runner: `dotnet build SistemaDDJ.sln`; `dotnet test` with isolated `DDJ_TEST_CONNECTION`; `deploy/prepare.ps1`; `deploy/publish.ps1`; `SistemaDDJ.exe --smoke-test`.

## Specs

S1. Offline desktop app with bundled PostgreSQL

> la app se va a desplegar en una computadora de el cliente y no debe requerir conexion a internet para funcionar, tampoco debe ejecutar scripts raros, solo darle click a un icono y que se ejecute como una app de escritorio, creando instancia de la bbdd (postgres) sin necesidad de intalar todo el entorno.

S2. Updatable without losing client data

> Ademas, considera que esta no es la version final, aun faltan cosas y se debe poder actualizar la app sin que el cliente pierda los datos que guarde en su bbdd

S3. Prepare current environment and deliver step-by-step

> prepara el ambiente actual para hacer el despliegue, y al final me das un paso a paso para saber como se hace

## Tasks

- [x] T1 — S1: Extract reusable `DdjWebApplication.Create` with host options (connection string, image root, URL, environment, HTTPS toggle) while keeping `Program.cs` and existing tests working. Route: inline. Risk: none (internal refactor, same behavior). Evidence: `AppSmokeTests` 20/20; build 0 errores.
- [x] T2 — S2: Add ordered `DatabaseMigrator` (Acceso → Inventario → Personalizacion InitialCreate → Clientes → Notificaciones → Integracion → Personalizacion pending), pending-migration detection, and integration test on an isolated fresh database. Route: inline. Risk: none (reuses existing migrations in documented order, covered by test). Evidence: `DatabaseMigratorTests` 1/1; fixture refactor `GestionClientesTests` + migrador 17/17.
- [x] T3 — S1/S2: Add `SistemaDDJ.Desktop` WinExe: data paths under `%LOCALAPPDATA%\SistemaDDJ\data`, local config, portable PostgreSQL bootstrap (`initdb`/start/stop/create DB), pre-migration backup with `pg_dump`, in-process web host, WebView2 window, single instance, error dialog/log, `--smoke-test` mode. Route: inline. Risk: item 5 (new deployment host/dependencies). Evidence: smoke test con PG embebido (15 migraciones, assets), segunda ejecución sin pendientes, respaldo `pg_dump` ante migración pendiente simulada, ventana WebView2 abierta y cierre limpio.
- [x] T4 — S1/S2: Add `deploy/prepare.ps1`, `deploy/publish.ps1`, Inno Setup installer script, `.gitignore` entries; prepare local build cache (PostgreSQL 18.1 portable, WebView2 runtime, Inno Setup) and produce `artifacts/installer/SistemaDDJ-Setup-<version>.exe`. Route: inline. Risk: item 5 (installer/release). Evidence: `prepare.ps1` descargó PG 18.1 + WebView2 e instaló Inno Setup 6.7.3; `publish.ps1` en `Release` generó `artifacts/installer/SistemaDDJ-Setup-1.0.0.exe` (376.6 MB) sin licencias externas (L5).
- [x] T5 — S3: Document deployment/update/backup steps in `README.md`, update `docs/ai/MEMORY.md` and architecture notes. Route: inline. Risk: none (docs). Evidence: README sección "Despliegue en PC del cliente (Windows)", ARCHITECTURE, AGENTS y MEMORY actualizados.
- [x] T6 — S1/S2: Verify build, migrator integration test, Desktop smoke test with bundled portable PostgreSQL, installer artifact. Route: inline. Risk: none (verification). Evidence: build 0 errores; pruebas no-navegador 171/171; `ImagenesBrowserTests` 1/1; smoke test de `artifacts/publish/SistemaDDJ/SistemaDDJ.exe` en `Release` con `pgsql` incluido pasó (exit 0); instalador `SistemaDDJ-Setup-1.0.0.exe` instalado en silencio (exit 0), smoke test del ejecutable instalado pasó (exit 0) y desinstalación silenciosa exit 0.

## Log

L1. Requirements from the conversation:

> Como voy a hacer para mostrarle los avances al cliente? la app se va a desplegar en una computadora de el cliente y no debe requerir conexion a internet para funcionar, tampoco debe ejecutar scripts raros, solo darle click a un icono y que se ejecute como una app de escritorio, creando instancia de la bbdd (postgres) sin necesidad de intalar todo el entorno. como puedo acer eso? no modifiques solo dimelo.
> Ademas, considera que esta no es la version final, aun faltan cosas y se debe poder actualizar la app sin que el cliente pierda los datos que guarde en su bbdd

L2. Current request:

> prepara el ambiente actual para hacer el despliegue, y al final me das un paso a paso para saber como se hace

L3. Implementation notes (2026-12-30):

- `DdjWebApplication.Create` extraído en `src/SistemaDDJ.Web/DdjWebApplication.cs`; `Program.cs` solo lo invoca. `Microsoft.EntityFrameworkCore.Relational` 10.0.14 agregado directo en Web para que el host de escritorio resuelva la misma versión que la web.
- `DatabaseMigrator` en `Infrastructure/Persistence`; `BaseDatosPruebaInventario` ahora lo reutiliza. Prueba de integración `DatabaseMigratorTests` sobre base nueva aislada `web_ddj_mig_<guid>_tests`.
- `SistemaDDJ.Desktop` (WinExe `net10.0-windows`, SDK Razor para heredar assets estáticos de Web, `AssemblyName=SistemaDDJ`, icono `favicon.ico`). `ProcessRunner` no redirige stdout/stderr en `pg_ctl start/status/stop` porque el proceso hijo hereda el pipe y bloquearía la lectura.
- Verificado en local: smoke test con conexión externa (20/20 AppSmokeTests tras refactor), migrador en base aislada, smoke test con PostgreSQL embebido (initdb, arranque, creación de base, 15 migraciones, assets estáticos), segunda ejecución sin migraciones pendientes y simulación de migración pendiente con respaldo `pg_dump` automático, y arranque de ventana WebView2 con cierre limpio.
- `deploy/prepare.ps1`, `deploy/publish.ps1` e instalador `deploy/installer/SistemaDDJ.iss` creados; `.deploy/` ignorado en git; docs actualizadas en README, ARCHITECTURE, AGENTS y MEMORY.

L4. Bloqueo de licencia ImageSharp (2026-12-30):

- `dotnet publish -c Release` falla en `SixLabors.ImageSharp` 4.1.4: `No Six Labors license found` (el check solo tolera errores en Debug). La dependencia ya existía en `SistemaDDJ.Web.csproj`; no se cambió la versión ni se evadió el control.
- `publish.ps1` acepta `-ImageSharpLicenseKey`, `-ImageSharpLicenseFile`, `SIXLABORS_LICENSE_KEY`/`SIXLABORS_LICENSE_FILE` o `.deploy\sixlabors.lic` (ignorado por git), y falla temprano con mensaje claro en `Release` si falta.
- Resuelto en L5: la licencia no está disponible en Venezuela, así que se reemplazó la librería por SkiaSharp (MIT) y `publish.ps1` en `Release` ya no requiere licencia.
- Suite de pruebas sin navegador tras los cambios: 171/171 correctas.

L5. Migración a SkiaSharp (2026-12-30):

> hay un problema con la licencia, no esta disponible en venezuela, que alternativa tenemos? estoy viendo que podríamos usar SkiaSharp, solucionemos eso primero antes de seguir

- La licencia de SixLabors.ImageSharp no está disponible en Venezuela; se reemplaza `SixLabors.ImageSharp` 4.1.4 por `SkiaSharp` 4.159.0 (MIT, sin clave de licencia, binarios nativos Win32 incluidos, codecs JPG/PNG/WebP).
- `AlmacenImagenesProducto.Procesar` conserva validación por magic bytes, formatos JPG/PNG/WebP, reescritura a máximo 1600 px manteniendo proporción (muestreo `SKCubicResampler.Mitchell`), calidad JPG 82 / WebP 85, hash SHA256 y clave GUID; los tests de imagen ahora generan PNG con SkiaSharp y añaden cobertura de los tres formatos y del redimensionado.
- Se retiraron los parámetros/chequeos de licencia de `deploy\publish.ps1`, `.gitignore` y README; docs actualizadas (AGENTS, ARCHITECTURE, MEMORY).
- Verificado: build 0 errores; `ImagenesProductoTests` 5/5 (JPG/PNG/WebP + redimensionado a 1600 px manteniendo proporción); suite no-navegador 171/171; `ImagenesBrowserTests` 1/1 (se renombró la categoría de prueba `Tazas` a `Tazas de prueba` para no chocar con el seeder de Development tras recrear la base de pruebas); `deploy\publish.ps1` en `Release` generó `SistemaDDJ-Setup-1.0.0.exe` (376,6 MB) sin licencia y el smoke test del ejecutable publicado pasó (exit 0), con `SkiaSharp.dll` y `libSkiaSharp.dll` presentes en la publicación.

L6. Entrega (2026-12-30):

- Commit `67b006a` (`feat(despliegue): add offline Windows desktop installer with bundled PostgreSQL`) pusheado a `origin/feature/despliegue`, 29 archivos, +1620/-144. Cambios no relacionados en `.atl/` preservados sin commitear.
- Flujo de merge del repo: `feature/despliegue` → `develop` → `main` en cadena. Confirmado por el usuario: merges fast-forward a `develop` (`efa0705..440a3a9`) y `main` (`cce7f3b..440a3a9`) pusheados a `origin`. `gh` no está instalado en esta máquina, por lo que se hicieron merges locales en vez de PRs; `.atl/` preservado sin commitear.
