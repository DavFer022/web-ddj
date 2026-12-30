# Backlog extras
Base: `develop` (`b3aeada`); first branch: `feature/inventario-extras`. Delivery: `ask-on-risk`; forecast >400 authored lines across modules; no commit or push without explicit confirmation.
Runner: `dotnet test SistemaDDJ.sln` against an isolated PostgreSQL `*_tests` database.

## Specs

S1. `HU: Imprimir reporte en pdf de compras`

> **Como** trabajador de la tienda **Quiero** poder imprimir un reporte de las compras de productos e insumos realizadas y almacenadas en la bbdd con un formato facil de leer **Para** controlar cuales han sido las compras.
> Seguir el formato del reporte.
> Permitir filtros por rango de fechas

S2. `HU: Agendar y ver ordenes de Servicio desde el Calendario`

> **Como** trabajador de la tienda **Quiero** poder clickear en un dia del calendario y tener la opcion de agendar una orden de servicio y/o ver los que ya estan agendados **Para** agilizar la agenda tanto para ver como para crear otros.
> Agregar un boton flotante desactivado que lleve a realizar una orden de servicio
> Al hacer click en un dia del calendario se debe de seleccionar y habilitar el boton de crear orden
> Ver detalle de las Ordenes ya registradas

S3. `HU: Agregar carga masiva desde una hoja de calculo`

> **Como** trabajador de la tienda **Quiero** Subir un archivo de hoja de calculo de google con todos las secciones y productos registrados previamente **Para** no tener que llenar la bbdd manualmente con los datos que teniamos registrados.
> subir el archivo y que distinga las columnas (producto, categoria, sku si tiene etc) y llene la bbdd con los datos correctos
> Evitar duplicaciones en datos
> Si hay errores de subida guardarlos, reportarlos y decir que cambiar para que funcione
> El archivo tiene distintas paginas, buscar que datos se guardan en cada una y extraerlos de ahi

S4. `HU: Agregar una visualuizacion de qr con la informacion del producto`

> **Como** trabajador de la tienda **Quiero** Escanear el qr con la informacion de un producto de venta **Para** ver la informacion de manera rapida
> El sistema debe generar un qr con la info del producto que se pueda imprimir para pegarlo en la etiqueta del producto y consultar su precio (principalmente)
> Lo va a escanear con el telefono y se va a mostrar en texto plano, en forma de tabla
> Cuando le doy a la opcion de Ver etiqueta, no quiero que me mande a otra pagina si no que abra un modal flotante con el codigo qr (sin el texto) y con el boton de imprimir
> El cambio de color pasa luego de que abro una vista previa del pdf para imprimir, arreglalo

S5. Browser verification for the S4 print-preview and modal behavior

> usa playwright, descargalo y configuralo para las pruebas, agregalo en el flujo de verificacion

## Tasks

- [x] T1 — S1: Implemented inline; RED 4/4, GREEN 4/4; DB tests cover inclusive boundaries and historical costs. User confirmed the purchase report works.
- [x] T2 — S4: `Ver etiqueta` abre un diálogo QR-only y la paleta clara queda fija contra cambios del sistema; verificada en navegador real por Playwright (`QrPrintBrowserTests`), que cubre tema, modal, impresión y PDF. Sin commit. Risk: item 5 (QRCoder, el verificador no reprodujo defectos); item 6 cerrado por la prueba de navegador.
- [x] T3 — S3: Spreadsheet import implemented in `feature/inventario-productos` (tracked as T11 there): `/inventario/carga-masiva`, OOXML reader without new dependencies, `Ropa`/`Accesorios`/`Higiene`, SKU preserved, blank Costo = 0, initial stock as `ENTRADA`/`AJUSTE`, duplicate skipping and per-row error report. Real workbook `Inventario DDJ.xlsx`: 263 imported, 1 error (`Ropa` fila 211, `-0205---`). Commit `2767c28`, merged to `develop` (`e2bffd1`, PR #7).
- [x] T4 — S2: Calendar actions on `feature/personalizacion-calendario` (from `develop` 8cfd7b2). FAB disabled until a day is selected; selecting a day enables it and opens the existing order form with `?fecha=yyyy-MM-dd`; clicking an order opens a detail dialog. RED 3/3 against baseline, GREEN 4/4 plus regression; suite 109/109; build 0 errors. Route: inline (no writer trigger). Commit `a1facb9` pushed to `origin/feature/personalizacion-calendario`. Risk: none (UI addition; shared creation handler reused unchanged).
- [x] T5 — S5: Playwright .NET (`Microsoft.Playwright.Xunit` 1.65.2) y Chromium instalados vía `tools/PlaywrightBrowserInstaller`; `QrPrintBrowserTests` 1/1 y suite completa 105/105; comandos documentados en `README.md` y `AGENTS.md`. Sin commit. Risk: item 5 (dependencia de prueba y runtime de navegador).

## Log

L1. Vamos a hacer las HU extras

L2. Worktree clean at `b3aeada`, matching the local `origin/develop` tracking ref. No remote operation. Start with Inventory; keep Personalización on a separate branch per repository policy. No report template or workbook is tracked; use the existing purchase print layout for T1 until a different template is supplied.

L3. T1 uses inclusive dates in server-local time (as in the purchase history), historic detail costs, and the existing print stylesheet. The first RED attempt encountered a running app locking the normal binaries; a separate temporary output directory avoided the lock and produced the expected RED. Focused HTTP tests passed (4/4), the build passed with existing warnings, and the full isolated PostgreSQL suite passed (96/96). Visual PDF review in a browser is still pending. Risk: none (report-only query, new route, no changes to historical data or shared behavior).

L4. T2 uses QRCoder 1.9.0, explicitly approved for anonymous restore from NuGet.org. The QR encodes a plaintext two-column summary (name, code, SKU, USD price); the label is printable and is only generated for active sale products. Focused test-first checks passed (3/3), including PNG signature and HTTP route/filter behavior. Risk: item 5 (new third-party dependency); independent verification remains required. User did not authorize GitHub CLI access, so the possible Gentle AI report remains unfiled; no GitHub operation was performed.

L5. Final local verification after T1 and T2: full solution build succeeded (0 errors, 1 existing warning); full PostgreSQL-isolated suite passed (99/99). The build and tests used an output directory under the approved temporary location. Passive documentation check remains; browser visual verification of PDF/QR printing remains pending. T1 Risk: none. T2 Risk: item 5 (third-party package).

L6. The independent verifier found no reproduced code defect, but returned partial: S2/S3 remain unimplemented; its scratch environment lacked PostgreSQL and a browser for S1/S4 integration/print probes. Parent added its S1 historical-cost/date-boundary probe and S4 plaintext-sanitization/blank-input probes; the targeted recheck passed 12/12. The full suite was not rerun after these test-only additions; the prior full run was 99/99. No GitHub operation or provider report occurred because remote GitHub CLI access was denied. T2 remains item 5; feature status stays partial.

L7. El cambio de color pasa luego de que abro una vista previa del pdf para imprimir, arreglalo
Cuando le doy a la opcion de Ver etiqueta, no quiero que me mande a otra pagina si no que abra un modal flotante con el codigo qr (sin el texto) y con el boton de imprimir
El reporte de compra funciona,

L8. `MudThemeProvider` had `ObserveSystemDarkModeChange=true` by default, allowing a system palette change to switch the app from `PaletteLight` to `PaletteDark` after print preview. Set `IsDarkMode=false` and `ObserveSystemDarkModeChange=false`. Replaced the QR label route with a `MudDialog`; the modal shows only the QR image and print/close buttons, while print CSS scopes the sheet to the QR image. The report route/code is unchanged. Test-first: the old navigation assertion failed RED; focused report/QR checks passed 6/6; full build passed (0 errors, 1 existing warning) and full suite passed 104/104. Browser preview/visual confirmation still pending. Risk: item 6; QRCoder retains item 5.

L9. User confirmed: “El reporte de compra funciona,”. T1 is accepted; this correction did not modify the report. Independent verification found no reproduced code defect but could not verify the browser print-preview transition; S4 stays partial pending manual browser confirmation.

L10. Parent spot-check after the independent verifier: focused report/QR tests passed 6/6 on the existing isolated `web_ddj_extras_tests` database. No report source was changed. No commit or push.

L11. usa playwright, descargalo y configuralo para las pruebas, agregalo en el flujo de verificacion

L12. Playwright integration: `Microsoft.Playwright.Xunit` 1.65.2 added to the test project; Chromium installed with `tools/PlaywrightBrowserInstaller` because the PowerShell execution policy blocks `playwright.ps1`. `QrPrintBrowserTests` starts the real app on a free loopback port with `web_ddj_extras_tests` and a dark-scheme browser context; it asserts the appbar/button color, the QR-only dialog, one `window.print()` call, print-media isolation, a valid PDF, and the unchanged color after returning to screen media. Focused check 1/1; full suite 105/105; build 0 errors. README and AGENTS.md document the install and browser-test commands inside the verification flow. No commit or push.

L13. Commit `c8ab2d1` (`feat(inventario): add purchase report, QR label dialog, and browser tests`) with 24 files (1088 insertions, 25 deletions); pushed to `origin/feature/inventario-extras` with upstream set. No pull request opened because remote GitHub CLI access is not authorized. `.atl/` tooling caches were left out of the commit.

L14. Continúa con el S2. Merge to `develop` is done (`8cfd7b2`, PR #5); worktree clean on `feature/personalizacion-calendario` branched from that base. S2 = calendar actions on `/personalizacion` (Personalización): disabled floating create-order button until a day is selected, day selection enables it and opens the existing order form with that date, and a detail view for orders already on the calendar. Test-first with Playwright (browser interaction); keep the existing `CrearOrdenServicio` flow as the single creation path.

L15. S3/T3 closed with `2767c28` on `feature/inventario-productos` and merged to `develop` (`e2bffd1`, PR #7). Decision: blank `Costo` = 0 for the 151 `Ropa` rows without cost in `Inventario DDJ.xlsx`; real workbook yields 263 imported and 1 reported error (`Ropa` fila 211, `-0205---`).

L15. Implemented inline: `Customization.razor` now has a disabled `MudFab`, clickable day cells (keyboard accessible) that set `_fechaSeleccionada`, and order chips that open `DetalleOrdenCalendarioDialog` using `ConsultarOrdenesServicio` and `IClientesPublicApi`. `OrdenesServicio.razor` reads `?fecha=yyyy-MM-dd` and opens the existing creation form with that date; `app.css` adds the selected-cell style. The app host for browser tests moved to `AppHostBrowser` (shared by QR and calendar tests). RED 3/3 against the pre-change product (fixture bug fixed first), then GREEN 4/4 including a regression for the no-query route; `QrPrintBrowserTests` still passes 1/1; full suite 109/109; build 0 errors. Tests used `--artifacts-path` because the development app locks the normal binaries. No commit or push.

L16. User approved commit and push, including whatever was in staging; staging was empty, so the 11 task files were staged together. Commit `a1facb9` (`feat(personalizacion): add calendar day selection and order details`, 504 insertions, 129 deletions) pushed to `origin/feature/personalizacion-calendario` with upstream set. Worktree clean. No pull request opened; merging into `develop` remains a user/maintainer decision.
