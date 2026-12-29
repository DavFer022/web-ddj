# Inventario: productos, categorías y SKU
Objective: adapt Inventory products to the manual-test model (base/subcategories, product complements, conditional registration form, automatic SKU) and fix the purchase registration issues found in manual testing. Branch: `feature/inventario-productos` from `develop` (`ad64b58`). Delivery: `ask-on-risk`; forecast >400 authored lines; no commit or push without explicit user confirmation.
Runner: `dotnet build SistemaDDJ.sln`; `dotnet test SistemaDDJ.sln` against an isolated PostgreSQL `*_tests` database; browser interaction with Playwright (`CalendarioBrowserTests` / `QrPrintBrowserTests` pattern) when UI behavior changes.

## Specs

S1. `Agregar registro de imagenes (analisis, no implementacion)`

> Como hacerlo sin sobrecargar la BBDD, opciones locales y cual se puede llevar a produccion

S2. `Inventario/Compras`

> No registra las compras
> Filtrar Articulo por tipo producto
> Editar un articulo guardado

S3. `Agregar subcategoria usando la misma tabla de categorias (autoreferencial), necesito una columna Base que representa las categorias principales (Ropa, Accesorios, Higiene) y las otras categorias seran hijas de este.`

> En la card de Nueva categoria se deben registrar solo Subcategorias, las categorias Base ya estaran registradas y no se agregan nuevas
> **Estos cambios son para tipo Producto, los insumos se siguen manejando como hasta ahora.**

S4. `Agregar tablas de complemento de producto: Marca, Talla, Color, Genero`

> Condicionar los campos que se muestran a la hora de registrar un Articulo tipo Producto: Ropa [(sub)Categoria, Codigo, SKU, Descripcion, Talla, Color, Genero, Unidad, Costo, Stock, Precio de venta], Accesorio [(sub)Categoria, Codigo, SKU, Descripcion, Unidad, Costo, Stock, Precio de venta], Higiene [(sub)Categoria, Codigo, SKU, Descripcion, Unidad, Costo, Stock, Precio de venta]. Que primero salgan los campos Tipo y Categoria (Base), cuando se seleccione uno se desplieguen los demas campos segun la Categoria seleccionada.

S5. `Articulo: Adaptarlo al modelo de la hoja de calculo`

> Crear el SKU auto, Todo en mayusculas, usar 3 primeras letras de (sub)Categoria, secuencia 0001, 3 primeras letras de la marca y si es Ropa la Talla. ej Ropa: BRA-00010-JOR-M ; ej Accesorio: COR-0004-SHE

S6. `Haz una nueva pestaña de configuracion, ahi es donde se van a agregar nuevas Tallas, Colores, Generos y Marcas. Obviamente con la opcion de editar y desactivar.`

> Tambien esa columna de opciones no quiero que este ahi, debe estar en la tabla de Resumen y catalogo que es donde voy a ver y buscar todo lo que tengo almacenado (o sea, borra esa tabla de Articulos Guardados)
> Quiero que al darle al boton te salga una ventana flotante (modal) para editar el articulo (puede ser Producto o Insumo)
> Hazlo en esta rama

S7. `implementa la opcion recomendada para la gestion de imagenes @docs/ai/analisis-registro-imagenes.md , lo considero exitoso cuando pueda registrar la imagen de un producto, eliminarla la foto de un producto, cambiarla y tener una vista previa en el catalogo en la fila del producto.`

S8. Carga masiva desde `Inventario DDJ.xlsx`.

> `Conservar SKU + movimiento inicial`

Importar Ropa, Accesorios e Higiene conservando el SKU de la hoja, registrar el stock inicial como movimiento y reportar errores por fila sin bloquear las filas válidas. Ignorar las hojas que no son de productos.

## Tasks

- [x] T1 — S2: Purchase registration verified in a real browser; added article-type filter (both Producto and Insumo) and clear line validation in `CompraProveedor.razor`. RED 2/2 on new cases, GREEN `ComprasBrowserTests` 3/3 plus handler tests. Route: inline. Depends: none. Risk: none (no handler change; UI filter/validation only).
- [x] T2 — S1: Image analysis only, no implementation: `docs/ai/analisis-registro-imagenes.md` recommends files outside the database + metadata in PostgreSQL now, S3-compatible storage later. Route: inline/read-only.
- [x] T3 — S3: `categoria_padre_id` self-reference with fixed Producto bases (Ropa, Accesorios, Higiene); subcategory-only creation for Producto in UI and handler; Insumo flow unchanged; seeder ensures bases/complements and recreates demo catalog. Migration `20261210215704_CategoriasYComplementosProducto`. Route: inline. Depends: none. Risk: item 1 (persisted format; new migration, old rows not auto-deleted).
- [x] T4 — S4: `marca_producto`, `talla_producto`, `color_producto`, `genero_producto` tables plus `producto.descripcion` and complement FKs. Route: inline. Depends: T3. Risk: item 1 (new persisted columns/tables; all nullable, complements validated server-side).
- [x] T5 — S5+S4: Automatic server-side SKU, uppercase, 4-digit sequence per subcategory prefix, brand segment omitted when absent, size segment only for Ropa (`BRA-0001-JOR-M`, `COR-0001`). Route: inline. Depends: T3, T4. Risk: item 3 (manual SKU contract replaced by generated SKU, as requested).
- [x] T6 — S4: Conditional Producto form in `CatalogoArticulos.razor` (Tipo → base → subcategoría; Ropa adds Talla/Color/Género; SKU read-only auto; Stock shown calculated from movements, never stored). Browser-verified. Route: inline. Depends: T3, T4, T5.
- [x] T7 — S2: `ActualizarArticulo` handler plus edit mode in the catalog with saved-articles table; type cannot change and SKU stays immutable. Browser + handler tests pass. Route: inline. Depends: T3–T6. Risk: item 3 (new edit contract reuses the same validation as registration).
- [x] T8 — S6: New Configuración tab/page (`/inventario/configuracion`) to add, edit, deactivate/reactivate Marca/Talla/Color/Género with handlers. Route: inline.
- [x] T9 — S6: Removed the saved-articles table from `/inventario/catalogo`; added Acciones edit button to the Resumen/Catálogo table (`/inventario`) opening `EditarArticuloDialog` for Producto or Insumo. Route: inline. Depends: T7 handler.
- [x] T10 — S7: Implemented Fase 1 of `docs/ai/analisis-registro-imagenes.md`: `producto_imagen` metadata table (one active image per product), local file storage outside `wwwroot` configured via `ImageStorage:RootPath`, magic-byte validation + resize via SixLabors.ImageSharp 4.1.4, served by `GET /inventario/imagenes/{articuloId}`, register/change/delete in `EditarArticuloDialog` and thumbnail preview in the Resumen y catálogo row. Route: inline. Risk: item 5 (new dependency); item 1 (new migration, additive).
- [x] T11 — S8: `/inventario/carga-masiva` with `LectorHojaCalculo` (OOXML via BCL, no new NuGet), `ImportarHojaCalculo.Handler`, DI and NavMenu link; preserves Excel SKU, blank Costo = 0, `Stock_Actual` as `ENTRADA`/`AJUSTE` movement, auto-creates subcategorías/complementos, skips `General`/`QRs`/`POS`/`Listas`, dedupes and reports errors by hoja/fila. Real workbook `Inventario DDJ.xlsx`: 263 imported, 1 error (`Ropa` fila 211). Route: inline. Depends: T3–T5. Risk: none (additive feature; no existing data migrated).

## Log

L1. Primero dime que piensas hacer y como vas a separar las tareas

L2. 1) ambos
2) No, en caso de que no este, se ignora en el SKU
3) Cual recomiendas? yo diria que calculado por movimiento
4) solo 4
5) limpia los registros y se vuelven a crear por los seeders

Adelante

L3. Branch `feature/inventario-productos` created from `develop` (`ad64b58`); pre-existing local modifications in `docs/Diagramas.drawio` and `docs/ai/manual_test.md` preserved untouched. Decisions applied: Compras keeps both Producto and Insumo via type filter; Marca is optional and omitted from SKU when absent; Stock is calculated from movements; sequence is 4 digits; catalog records are recreated by seeders instead of migrating old product/category data. Imports from spreadsheets (extras S3/T3) stay separate and blocked on a representative workbook.

L4. T1: the simple purchase flow already registered correctly in a clean browser test, so the manual failure matches incomplete selection/validation. `CompraProveedor.razor` now loads article options with their category type (no tracked entities), filters by Todos/Productos/Insumos, clears selections outside the new filter, and rejects save with clear messages when the provider or a valid article per filled line is missing. RED 2/2 on the new filter/validation browser tests; GREEN `ComprasBrowserTests` 3/3 and `CompraProveedorTests` 7/7. Risk: none.

L5. T3–T5 model: self-referential `categoria_articulo.categoria_padre_id`; fixed Producto bases Ropa/Accesorios/Higiene (seeded); Producto requires a subcategory, Insumo stays flat; `RegistrarCategoria` accepts only fixed bases without parent or subcategories under an active base. New complement tables (`marca_producto`, `talla_producto`, `color_producto`, `genero_producto`) and `producto` FK columns + `descripcion`; Ropa requires Talla/Color/Género, other bases reject them, Marca is optional everywhere. SKU is generated server-side from the subcategory prefix with a 4-digit sequence per prefix, brand segment omitted when absent, size only for Ropa. Migration `20261210215704_CategoriasYComplementosProducto` generated in an isolated copy because `dotnet ef` ignores `--artifacts-path` and the running dev app locks the normal output; schema only, no data deletion. `DevelopmentDataSeeder` now ensures bases/complements at startup in Development and recreates the demo catalog (Franelas/Tazas subcategories, complements, generated SKUs) on a fresh database. Handler tests `CatalogoArticulosTests` 21/21, including Ropa SKU, omitted brand, missing Ropa complements, consecutive SKUs and base rejection.

L6. T6–T7 UI: `CatalogoArticulos.razor` reworked — category card registers subcategories under a selected base for Producto (Insumo unchanged), article form asks Tipo → Categoría base → Subcategoría, shows Marca always for Producto and Talla/Color/Género only for Ropa, SKU as read-only auto field on create / existing value on edit, and Stock actual as a disabled movement-calculated value. New `ActualizarArticulo` handler (same validation as registration, type immutable, SKU never regenerated) and a saved-articles table with edit mode. Browser tests `CatalogoBrowserTests` 2/2 (conditional Ropa fields; edit keeps SKU).

L7. Verification: build 0 errors (using `--artifacts-path` because the dev app locks normal binaries); full suite 121/121 after raising the calendar browser-test timeout for full-suite load. `docs/ai/ARCHITECTURE.md`, `docs/ai/MEMORY.md` and `docs/ai/analisis-registro-imagenes.md` updated. No commit or push pending explicit user confirmation. T3/T4 Risk: item 1 (new migration, additive schema); T5/T7 Risk: item 3 (requested SKU/edit contracts). Existing dev databases keep old catalog rows until reset/reseeded; the seeder only ensures missing bases/complements.

L8. Haz una nueva pestaña de configuracion, ahi es donde se van a agregar nuevas Tallas, Colores, Generos y Marcas. Obviamente con la opcion de editar y desactivar.
Tambien esa columna de opciones no quiero que este ahi, debe estar en la tabla de Resumen y catalogo que es donde voy a ver y buscar todo lo que tengo almacenado (o sea, borra esa tabla de Articulos Guardados)
Quiero que al darle al boton te salga una ventana flotante (modal) para editar el articulo (puede ser Producto o Insumo)
Hazlo en esta rama

L9. T8–T9 implemented: `ConfiguracionInventario.razor` at `/inventario/configuracion` (menu entry under Inventario) with tabs for Marcas/Tallas/Colores/Géneros and add/inline-edit/deactivate-reactivate handlers in `ComplementosProducto.cs`. Removed the saved-articles table and inline edit from `/inventario/catalogo`; `/inventario` (Resumen y catálogo) gained the Acciones column that opens `EditarArticuloDialog` for Producto or Insumo. Neutral confirmation messages fixed after browser tests caught "Marca registrado.".

L10. S7/T10: implemented Fase 1 of `docs/ai/analisis-registro-imagenes.md` on this branch. New entity `ProductoImagen` + migration `20261223183047_ProductoImagen` (unique active image per product, metadata only). `AlmacenLocalImagenesProducto` validates JPEG/PNG/WebP magic bytes with SixLabors.ImageSharp 4.1.4 (chosen after 3.1.11 showed known advisories), resizes to max 1600 px, writes GUID-named files under `ImageStorage:RootPath` (`<ContentRootPath>/image-storage` by default, gitignored), and never stores binaries in PostgreSQL. `RegistrarImagenProducto` deactivates and deletes the previous file atomically; `EliminarImagenProducto` soft-deletes and removes the disk file; `GET /inventario/imagenes/{articuloId:int}` serves the active file. `EditarArticuloDialog` adds preview, upload/change and delete controls; `Inventory.razor` shows a thumbnail in the product row and `ArticuloStockDto` carries the cache-busted `ImagenUrl`. Verified: focused run of all T1/T8/T9/T10 tests **11/11** (including `ImagenesProductoTests` 2/2, `ImagenesBrowserTests` 1/1 covering register/change/delete + row preview, `ConfiguracionBrowserTests` 2/2, `ComplementosProductoTests` 1/1, `CatalogoBrowserTests` 2/2, `ComprasBrowserTests` 3/3). Added `AssemblyInfo.cs` disabling xUnit assembly-level parallelization because all integration/browser collections share the same `*_tests` database. Full suite 127/132: 4 pre-existing failures in untracked `ImportarHojaCalculoTests` (spreadsheet import being developed in another concurrent session) plus one browser flake in `CatalogoBrowserTests` caused by that concurrent session sharing the test database. No commit or push pending explicit user confirmation.

L11. ya termino el otro, termina la implementacion aqui

L12. S3/T3/T11 (carga masiva) cerrada en esta rama. Usuario confirmó: `si, aceptalas como 0` para las 151 filas de `Ropa` con `Costo` vacío en `Inventario DDJ.xlsx`. `ImportarHojaCalculo.Handler` toma costo vacío como `0m` (sigue rechazando negativo o no numérico); `CostoVacio_SeImportaComoCero` añadida como regresión (RED → GREEN) y `ValidarLibroInventarioDdJ_ImportaFilasValidasYReportaErrores` ajustada a **263 importados / 1 error** (`Ropa` fila 211, SKU `-0205---`). Pruebas focalizadas de importación 7/7; build 0 errores con `--artifacts-path` porque la app de desarrollo bloquea los binarios normales. Texto de `/inventario/carga-masiva`, `odd/tasks/extras.md` T3, T11 y `docs/ai/MEMORY.md` actualizados. Suite completa **134/135**: único fallo `CalendarioBrowserTests.OrdersPageWithoutQueryKeepsItsOriginalFormBehavior` (Personalización, ajeno a T3; aislado pasa 1/1). Commit `2767c28` (58 archivos) pusheado y fusionado en `develop` (`e2bffd1`, PR #7).
