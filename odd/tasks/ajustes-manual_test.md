# Ajustes de pruebas manuales
Objective: aplicar por partes los ajustes de `docs/ai/manual_test.md` (entregado por el usuario el 2026-12-29), sin implementarlos todos de una. Branch: `feature/ajustes-ui` desde `develop` (`92bd81e`). Delivery: `ask-on-risk`; sin commit ni push sin confirmación explícita; preservar `docs/ai/manual_test.md` y otros cambios locales previos.
Runner: `dotnet build SistemaDDJ.sln --artifacts-path C:/Users/Dell/AppData/Local/Temp/opencode/ddj-ajustes-artifacts`; `dotnet test SistemaDDJ.sln --artifacts-path ...` con PostgreSQL aislado `*_tests` y Playwright.

## Specs

S1. `# Generales`

> - Los chips de notificaciones (registro exitoso, fallido etc) quedan en la parte de arriba y si estamos en el fondo de la pagina no se ven. Tienen que ser flotantes de manera que se vean siempre sin importar en donde este (como los Alerts pero sin bloquear nada)
> - Inputs html deben corresponder con el tipo que van a recibir (txt es txt, correo es email, enteros con enteros etc) revisar cuales para filtrar y validar datos desde el front

S2. `# Modulo Configuracion`

> - poner una barra de busqueda en todos las pestañas para filtrar rapido

S3. `# Modulo Cliente`

> - Cambiar Ver ficha -> Ficha
> - El registro de movimientos de puntos ponerlo en una pestaña a parte
> - Variacion de puntos aceptar solo numeros desde el front
>   - El input Cliente debe dejar poner texto y buscar, como lo hace Categoria Base y similares.
> - Cuando se registra el pago inicial, en la columna Notas de la ficha de el cliente sale el uuid de la orden, deberia salir la referencia de la orden
> - En ver Ficha, en la seccion Compras que se pueda ver los productos que se le vendieron al cliente (en un modal a parte, como la Lista de Categorias)

S4. `# Modulo Personalizacion`

> - En una nueva orden, en lineas de la orden, el input Tecnicas muestra el nr de ide, deberia mostrar el nombre de las tecnicas seleccionadas
>   - Input Insumos previsto, mostrar solo el nombre del insumo, no el codigo

S5. `# Modulo inventario`

> - El dashboard no registra bien los insumos, dice que hay 3 y tenemos 5 registrados
> - En Ventas, que haya la opcion de registrar a un nuevo cliente (sin salir desde esa pagina, con un modal)

## Tasks

- [x] T1 — S1: Avisos transitorios envueltos en `.avisos-flotantes` (fixed, sin bloquear) en 15 páginas; `InputType` Email/Teléfono/Number en campos de correo, teléfono, montos y puntos. `UiGeneralesBrowserTests` 1/1. Route: inline.
- [x] T2 — S2: Barra de búsqueda independiente por pestaña en `/inventario/configuracion` (filtro insensible a acentos) + `Immediate="true"` en alta. `ConfiguracionBrowserTests` 3/3. Route: inline.
- [x] T3 — S3: `Ver ficha` → `Ficha`; pestaña `Registro de puntos` separada de `Fidelidad`; variación numérica (T1); `MudAutocomplete` de cliente en `/clientes/beneficios`; `Notas` del pago inicial con `NumeroOrden` (compatibilidad con UUID en `ObtenerEstadoCuentaOrdenAsync`); modal `ProductosVentaDialog` desde Compras con `ListarProductosVentaAsync` aditivo en `IInventarioPublicApi`. Pruebas focalizadas `FullyQualifiedName~Clientes` 48/48. Route: inline.
- [x] T4 — S4: `MultiSelectionTextFunc="FormatearTecnicas"` en `MudSelect` de Técnicas (muestra nombres, no IDs) y `ToStringFunc` con solo `x.Nombre` en `MudAutocomplete` de Insumo previsto. `OrdenesLineasBrowserTests` 1/1. Route: inline.
- [x] T5 — S5: Corregido `ConsultarDashboardInventario` (`categorias.GetValueOrDefault(a.CategoriaId)` en vez de `a.Id`, RED 1/5 insumos → GREEN 5/5); alta de cliente desde `/inventario/ventas` con `NuevoClienteVentaDialog` vía `IClientesPublicApi.RegistrarClienteAsync` (reusa `RegistrarCliente.Handler`). `DashboardInventarioTests` 6/6, `VentasNuevoClienteBrowserTests` 2/2. Route: inline.

## Log

L1. 2026-12-29. Usuario: «@docs/ai/manual_test.md eso son los cambios que quiero hacer, no los hagas todas de una, ve por partes». Se divide en 5 partes por sección del archivo, una rama `feature/ajustes-ui` y verificación por parte. `docs/ai/manual_test.md` se deja sin modificar.

L2. T1 (S1): `.avisos-flotantes` en `app.css` (`position: fixed`, `top: 64px`, `right: 24px`, `z-index: 1200`, `pointer-events: none` en el contenedor y `auto` en los alerts); se envolvieron los bloques transitorios de éxito/error en 15 páginas sin tocar la lógica de handlers. `InputType.Email` en Correo (Clientes, Proveedores), `InputType.Telephone` en Teléfono/Número, `InputType.Number` en montos y puntos (Clientes). `UiGeneralesBrowserTests` verifica posición fija tras desplazarse y tipos HTML (1/1); suite completa 182/182.

L3. T2 (S2): búsqueda por pestaña en `ConfiguracionInventario.razor` con `_busquedas` por `TipoComplementoProducto` y normalización sin acentos; `Immediate="true"` en `_nombreNuevo` para evitar guardar el valor anterior al hacer clic en Agregar. Nueva prueba `LaBusquedaFiltraCadaPestanaPorNombre` (RED por enlace tardío → GREEN tras `Immediate`); `ConfiguracionBrowserTests` 3/3. Suite completa 183/183 salvo un flake de carga en `CatalogoBrowserTests.EditarDesdeResumenAbreModalYConservaElSku` (aislado 1/1).

L4. T3 (S3): `Notas` del pago inicial pasó a mostrar `NumeroOrden` (`OS-000xxx`) mediante parámetro aditivo `numeroOrden` en `IClientesPublicApi.RegistrarCargoYPagoInicialOrdenAsync`, passado desde `CrearOrdenServicio`. Regresión detectada: `ObtenerEstadoCuentaOrdenAsync` localizaba el `PAGO` por el UUID en `Notas`, por lo que `CancelarOrdenServicio` dejaba de ver el pago inicial y borraba el `CARGO`; corregido con parámetro aditivo `numeroOrden` y coincidencia por UUID o referencia. `FichaCliente.razor` separó la pestaña `Registro de puntos` de `Fidelidad`; `BeneficiosFidelidad.razor` usa `MudAutocomplete` para cliente y `Immediate="true"` en montos/motivo; `ProductosVentaDialog.razor` muestra líneas de cada compra vía `IInventarioPublicApi.ListarProductosVentaAsync` (aditivo). Verificación: `FullyQualifiedName~Clientes` 48/48, `CancelacionOrdenTests + PagosClienteTests` 12/12; suite completa con carga 181/187 por timeouts de navegador preexistentes (clases aisladas en verde).

L5. T4 (S4): `MudSelect` multiselección de Técnicas en `OrdenesServicio.razor` usa `MultiSelectionTextFunc="FormatearTecnicas"` (mapea los IDs seleccionados a `TecnicaPersonalizacion.Nombre`, documentación MudBlazor confirmada vía Context7); `MudAutocomplete` de Insumo previsto cambió `ToStringFunc` de `$"{Codigo} — {Nombre}"` a `Nombre`. Nueva prueba `OrdenesLineasBrowserTests` (1/1) verifica ambos textos en el navegador.

L6. T5 (S5): `ConsultarDashboardInventario.cs:79` buscaba la categoría por `a.Id` en lugar de `a.CategoriaId`, por lo que los insumos con `Articulo.Id != Categoria.Id` se contaban como productos (5 insumos → 1). Prueba RED `ConsultarDashboard_CuentaTodosLosInsumosAunqueLosIdsNoCoincidanConCategorias` (1 vs 5) → GREEN tras corregir la clave; `DashboardInventarioTests` 6/6. En `/inventario/ventas` se añadió botón `Nuevo cliente` y `NuevoClienteVentaDialog` (Nombre/Apellido/Correo/Teléfono con `InputType` y `Immediate`), que llama a `IClientesPublicApi.RegistrarClienteAsync` (reutiliza `RegistrarCliente.Handler`) y selecciona el cliente recién creado sin salir de la página. `VentasNuevoClienteBrowserTests` 2/2. Suite completa 190/191: único fallo `ConfiguracionBrowserTests.AgregarEditarYDesactivarUnaMarca` por carga (aislado 1/1).

L7. Commit local `0064b94` (`fix(ui): apply manual-test adjustments across modules`), 35 archivos / 1200 inserciones, sin push por decisión del usuario. `docs/ai/manual_test.md` excluido y preservado. Assess nativo sobre el slice commiteado (`--base-ref 92bd81e --committed-only`): `risk: medium`, `review_due: false` (`under_budget`).
