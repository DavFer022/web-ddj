---
titulo: Memoria del proyecto
descripcion: Memoria a corto plazo del estado actual del proyecto, Maximo ~50 lineas, resume o elimina lo que no sea relevante para el desarrollo de nuevas funcionalidades.
---

# Memoria del proyecto

## Estado actual

- Inventario (HU-04 a HU-10) y Personalización (HU-11, HU-13 a HU-16) están integrados en `develop`.
- `feature/inventario-extras` ya fusionada en `develop` (`8cfd7b2`, PR #5): reporte de compras (confirmado por el usuario) y QR modal; S4 verificada con Playwright (tema claro tras preview, modal solo QR). Seguimiento en `odd/tasks/extras.md`.
- `feature/personalizacion-calendario` desde `develop`: S2 implementado y verificado en navegador; commit `a1facb9` pusheado a `origin/feature/personalizacion-calendario` (sin PR).
- `feature/inventario-productos` fusionada en `develop` (`e2bffd1`, PR #7, commit `2767c28`): Compras con filtro por tipo y validación clara; categorías base/subcategoría, complementos de producto, SKU automático, pestaña Configuración, modal de edición desde Resumen y catálogo, gestión de imágenes de producto (Fase 1 del análisis) y carga masiva desde `.xlsx` (`/inventario/carga-masiva`, SKU conservado, costo vacío = 0, stock inicial por movimiento). Seguimiento en `odd/tasks/inventario-productos.md` y `odd/tasks/extras.md`.
- Build: 0 errores; verificación focalizada de importación 7/7 y de Inventario 11/11 (Playwright + Chromium). Suite completa en `develop` 131/135 con 4 fallos de navegador por carga/timeouts (`ConfiguracionBrowserTests`, `ComprasBrowserTests`, `CargaMasivaBrowserTests`, `CalendarioBrowserTests`); el bloque de esas 4 clases aislado pasa 10/10. `AssemblyInfo.cs` desactiva el paralelismo a nivel de ensamblado dentro de esta solución.
- UI migrada a **MudBlazor 9.12.0** con layout, tema propio y selectores con autocompletado (`MudAutocomplete`). Rutas: `/inventario` (solo dashboard y catálogo con botón FAB sticky), `/inventario/catalogo` (alta de categorías y artículos), `/inventario/proveedores`, `/inventario/compras` (con historial de compras), `/inventario/ventas`, `/inventario/consumos` y `/inventario/ajustes`.
- `feature/clientes` desde `develop` (`e2bffd1`): HU-18 a HU-22 implementadas sin commitear — alta/edición/búsqueda y ficha integral de clientes (`/clientes`), cuenta corriente con cargos/pagos y control de sobrepago, catálogo de beneficios y puntos con ajustes compensatorios (`/clientes/beneficios`); carga de ventas a crédito vía `IClientesPublicApi` en la misma transacción de la venta; seguimiento en `odd/tasks/crm-clientes.md`. Build 0 errores (`--artifacts-path`), suite completa **181/181** (incluidas 3/3 Playwright de CRM y 4 sondas de regresión del verificador independiente).
- `feature/despliegue` fusionada por fast-forward en `develop` y `main` (`440a3a9`, desde `67b006a`): host de escritorio WinForms + WebView2 (`src/SistemaDDJ.Desktop`), `DdjWebApplication`/`DatabaseMigrator` reutilizables, scripts `deploy/prepare.ps1` y `deploy/publish.ps1` con instalador Inno Setup offline (PostgreSQL 18.1 portable + WebView2), e imágenes migradas a SkiaSharp 4.159.0 (MIT). Seguimiento en `odd/tasks/despliegue.md`.
- `feature/acceso` desde `develop` (sin commitear): HU-01, HU-02 y HU-03 implementadas con **Propuesta A** (ASP.NET Core Identity `IdentityUser<int>`/`IdentityRole<int>` sobre el esquema `acceso`, migración `20261231032741_IdentidadSobreAcceso`). Login/logout son endpoints HTTP con antiforgery (`/acceso/login`, `/acceso/logout`); `/acceso/configurar` crea el primer Admin en Production; `/acceso/usuarios` gestiona altas, roles, reseteo y baja lógica protegiendo al último Admin activo. EF Core y Identity actualizados a 10.0.16 por CVE-2026-133289. Seguimiento en `odd/tasks/acceso.md`.
- Pendientes: validar y confirmar commit/push de `feature/clientes`, `feature/despliegue` y `feature/acceso`.

## Decisiones y por qué

- Monolito modular con VSA: cada módulo es dueño de su esquema y `DbContext`; las FK cruzadas viven en `IntegracionDbContext`.
- Los módulos colaboran mediante `PublicApi` (`IAccesoPublicApi`, `IClientesPublicApi`, `IPersonalizacionPublicApi`), nunca inyectando otro `DbContext`; `IAccesoPublicApi.ObtenerUsuarioActualAsync` resuelve el usuario autenticado desde el `ClaimsPrincipal` (ya no devuelve el primer usuario activo).
- Stock calculado desde `detalle_movimiento_inventario`; las categorías definen el tipo de artículo y `stock_minimo` define bajo stock (0 es agotado).
- Proveedores usan `telefono_proveedor` (varios teléfonos, único por proveedor, máximo un principal); `proveedor.telefono` fue eliminado copiando los datos existentes.
- Compras consolidan líneas repetidas, actualizan el costo de referencia por línea y generan referencias `FAC-00001` con una secuencia sincronizada con referencias FAC previas; ventas guardan el precio aplicado como snapshot.
- El PDF de compra usa `window.print()` y el diálogo del navegador; no requiere una librería PDF.
- Las categorías se editan desde un diálogo; eliminar es baja lógica (`activo = false`) y se pueden reactivar.
- Productos: categorías como subcategorías de bases fijas (`Ropa`, `Accesorios`, `Higiene`); complementos `Marca/Talla/Color/Genero` en tablas propias, exigidos solo en Ropa (marca siempre opcional). El seeder asegura bases y complementos al iniciar en Development.
- SKU de producto: automático en el servidor (`BRA-0001-JOR-M`), secuencia de 4 dígitos por prefijo de subcategoría, sin marca si no hay; inmutable al editar. El stock se calcula desde movimientos, nunca se persiste.
- Imágenes de producto (Fase 1): binarios en `ImageStorage:RootPath` fuera de `wwwroot` (por defecto `<ContentRootPath>/image-storage`, gitignored), metadatos en `producto_imagen` (una imagen activa), validación por magic bytes + resize a 1600 px con SkiaSharp 4.159.0 (MIT; reemplazó a SixLabors.ImageSharp 4.1.4 porque su licencia no está disponible en Venezuela y bloqueaba `publish -c Release`), endpoint `GET /inventario/imagenes/{articuloId}`, alta/cambio/baja desde el modal de edición y miniatura en la fila de Resumen y catálogo.
- Los `MudAutocomplete` con entidades EF usan wrappers `record` al configurar `Strict="false"`, para reabrir opciones sin depender de igualdad por referencia.
- `AppSmokeTests` inyectan `DDJ_TEST_CONNECTION` mediante `ConfigureHostConfiguration` antes de que `Program` valide `DefaultConnection`; `InventarioModule` registra `IInventarioPublicApi` que consume Personalización.
- Ventas: precio fijo desde `producto.precio_venta`; la venta a crédito solo exige `cliente_id` (el cargo se hará en HU-19).
- Consumo de insumos: solo órdenes `PENDIENTE` o `EN_PROCESO`; descuenta stock y guarda el costo vigente del insumo.
- Ajustes/mermas: notas obligatorias, roles `Admin`/`Trabajador`, merma solo para insumos y nunca deja stock negativo. Las devoluciones quedan fuera de alcance.
- `articulo` no guarda `tipo`: lo hereda de `categoria_articulo.tipo`; dashboard, ventas, consumos y mermas unen artículo con categoría. `TipoCategoriaArticulo` es idempotente porque el cambio ya se había aplicado a mano en desarrollo.
- Los movimientos de compra/venta/consumo/merma guardan snapshots de costo o precio para no alterar el histórico.
- Órdenes: `numero_orden` por secuencia; el pago inicial >= 50% se registra como CARGO + PAGO vía `IClientesPublicApi` y se compensa si falla. Por el MER, PAGO se vincula en `notas`; `total_final` no ajusta automáticamente el cargo.
- Cancelación: con consumos se retiene el pago inicial y el CARGO se ajusta; sin consumos se elige el monto retenido (0 anula el CARGO).
- Calendario: grilla mensual con alertas calculadas (vencida / próximos 7 días) desde `vence_en`; al seleccionar un día se habilita el FAB que abre el formulario de orden con esa fecha (`/personalizacion/ordenes?fecha=yyyy-MM-dd`), y al pulsar una orden se muestra su detalle sin salir del calendario.
- Cada detalle de orden guarda `articulo` y `es_aportado_por_cliente`; son nulos en datos históricos y el formulario exige artículo al crear o editar.
- Se eliminó `asignado_a_usuario_id`: primero migra Integración y después Personalización; esta última usa `DROP COLUMN IF EXISTS` porque la columna ya faltaba en la base de desarrollo. Las bases nuevas aplican la migración inicial de Personalización antes de Integración.
- La vista de impresión usa `window.print()` (sin librería PDF), muestra abonos de `IClientesPublicApi` y formatea montos en USD (`en-US`); el cliente aún no tiene C.I./RIF.
- En autocompletados de Personalización se usa `Strict="false"` para que se puedan volver a abrir las opciones tras seleccionar; sus DTO son records.
- Despliegue de escritorio: el programa se instala por usuario en `%LOCALAPPDATA%\Programs\SistemaDDJ` y los datos viven aparte en `%LOCALAPPDATA%\SistemaDDJ\data` (`pgdata`, `images`, `config`, `backups`, `logs`); actualizar es reinstalar encima. `DatabaseMigrator` aplica el orden documentado, hace `pg_dump` previo si hay migraciones pendientes sobre una base existente y la ventana WebView2 apunta a `http://127.0.0.1:<puerto libre>`. `SistemaDDJ.exe --smoke-test` valida el arranque completo sin interfaz.
- `publish.ps1` compila en `Release` sin licencias externas tras migrar a SkiaSharp; el instalador para el cliente se genera con `deploy\publish.ps1`.
- Acceso con Identity: `AccesoDbContext` hereda `IdentityDbContext<Usuario, Rol, int>` y llama `ApplyModuleConventions` **antes** de las configuraciones explícitas (`Email`→`correo`, `Name`→`nombre`, `IdentityUserRole<int>`→`usuario_rol` con `usuario_id`/`rol_id`, tablas auxiliares `usuario_claim`/`usuario_login`/`usuario_token`/`rol_claim`). En Blazor Interactive Server `SignInManager` no tiene `HttpContext` en eventos del circuito, por eso login/logout son endpoints HTTP con `<AntiforgeryToken />`; `OnValidatePrincipal` rechaza cookies de usuarios inactivos. Para no dejar el sistema sin administración, la regla de HU-03 se interpreta como "proteger al último `Admin` activo".
- CRM: los handlers de `Clientes` solo usan `ClientesDbContext` e `IAccesoPublicApi`; la ficha integral compone en la página órdenes y compras mediante métodos de solo lectura aditivos de `IPersonalizacionPublicApi` e `IInventarioPublicApi`, evitando dependencias circulares entre módulos. El cargo de venta a crédito se registra por `IClientesPublicApi.RegistrarCargoVentaCreditoAsync` compartiendo la conexión/transacción de `InventarioDbContext`; los pagos rechazan sobrepasar el saldo salvo confirmación expresa; puntos nunca se borran (toda corrección es un movimiento compensatorio).

## Aprendizajes y errores a evitar

- Una transacción de una conexión no sirve en otra: los contextos que participan en una transacción deben compartir la conexión.
- La fixture de pruebas migra Personalización inicial, luego Integración y finalmente la migración pendiente de Personalización.
- `TRUNCATE ... RESTART IDENTITY CASCADE` centralizado conserva los roles semilla y evita conflictos entre pruebas.
- En Razor, `@bind` ya agrega `onchange`; para efectos secundarios usa `@bind:after`.
- Cada contexto necesita su propio `MigrationsHistoryTable`; sin perfil de lanzamiento, usar `ASPNETCORE_ENVIRONMENT=Development` para cargar User Secrets.
- Acceso: `MudCheckBox` envía `recordarme=on` (no `true`), por eso `/acceso/login` lo recibe como `string?` y acepta `on`/`true`/`1`. En bases de desarrollo migradas sin contraseñas, `DevelopmentDataSeeder` asigna las contraseñas de prueba a las cuentas conocidas preservando `id`; en Production, `/acceso/configurar` se habilita mientras ningún usuario activo tenga `password_hash` y recupera por correo la cuenta existente conservando `id` e historial.
- `AppHostBrowser` (tests Playwright): crear el usuario de navegador **antes** de arrancar el host para que `DevelopmentDataSeeder` no siembre datos extra; el host debe correr en `Development` (en `Production` sin publicar, `MapStaticAssets` no encuentra `MudBlazor.min.js` en `wwwroot`). `SecurityStamp` es obligatorio para `SignInManager.SignInAsync`; la captura de salida del host debe ser no bloqueante (`ReadToEndAsync` sobre un proceso vivo cuelga el test); `AppHostBrowser.IrAAsync` espera el WebSocket `/_blazor?id=` antes de interactuar para evitar timeouts de formularios/popovers.
- Cierre de ramas: validar y esperar confirmación explícita antes de commit/push; tras el merge a `develop`, hacer pull y crear la siguiente rama desde esa base.

## Próximos pasos

- Confirmar y fusionar `feature/acceso`, `feature/clientes` y `feature/despliegue`; evaluar el alta de primer Admin en bases migradas desde versiones previas.
- Correcciones locales previas preservadas sin commitear en `develop`: `docs/Diagramas.drawio` y `docs/ai/manual_test.md`.
