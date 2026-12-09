---
titulo: Memoria del proyecto
descripcion: Memoria a corto plazo del estado actual del proyecto, Maximo ~50 lineas, resume o elimina lo que no sea relevante para el desarrollo de nuevas funcionalidades.
---

# Memoria del proyecto

## Estado actual

- Inventario (HU-04 a HU-10) y Personalización (HU-11, HU-13 a HU-16) están integrados en `develop`.
- `feature/inventario-extras` ya fusionada en `develop` (`8cfd7b2`, PR #5): reporte de compras (confirmado por el usuario) y QR modal; S4 verificada con Playwright (tema claro tras preview, modal solo QR). Seguimiento en `odd/tasks/extras.md`.
- `feature/personalizacion-calendario` desde `develop`: S2 implementado y verificado en navegador; commit `a1facb9` pusheado a `origin/feature/personalizacion-calendario` (sin PR).
- Build: 0 errores; suite completa 109/109, incluidas `QrPrintBrowserTests` y `CalendarioBrowserTests` (Playwright + Chromium).
- UI migrada a **MudBlazor 9.12.0** con layout, tema propio y selectores con autocompletado (`MudAutocomplete`). Rutas: `/inventario` (solo dashboard y catálogo con botón FAB sticky), `/inventario/catalogo` (alta de categorías y artículos), `/inventario/proveedores`, `/inventario/compras` (con historial de compras), `/inventario/ventas`, `/inventario/consumos` y `/inventario/ajustes`.
- Pendientes de las extras: importar hoja de cálculo (falta archivo de ejemplo) y acciones del calendario en una rama de Personalización posterior al merge. Acceso y Clientes aún tienen funcionalidad pendiente.

## Decisiones y por qué

- Monolito modular con VSA: cada módulo es dueño de su esquema y `DbContext`; las FK cruzadas viven en `IntegracionDbContext`.
- Los módulos colaboran mediante `PublicApi` (`IAccesoPublicApi`, `IClientesPublicApi`, `IPersonalizacionPublicApi`), nunca inyectando otro `DbContext`; el usuario actual sigue siendo temporal hasta HU-01.
- Stock calculado desde `detalle_movimiento_inventario`; las categorías definen el tipo de artículo y `stock_minimo` define bajo stock (0 es agotado).
- Proveedores usan `telefono_proveedor` (varios teléfonos, único por proveedor, máximo un principal); `proveedor.telefono` fue eliminado copiando los datos existentes.
- Compras consolidan líneas repetidas, actualizan el costo de referencia por línea y generan referencias `FAC-00001` con una secuencia sincronizada con referencias FAC previas; ventas guardan el precio aplicado como snapshot.
- El PDF de compra usa `window.print()` y el diálogo del navegador; no requiere una librería PDF.
- Las categorías se editan desde un diálogo; eliminar es baja lógica (`activo = false`) y se pueden reactivar.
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

## Aprendizajes y errores a evitar

- Una transacción de una conexión no sirve en otra: los contextos que participan en una transacción deben compartir la conexión.
- La fixture de pruebas migra Personalización inicial, luego Integración y finalmente la migración pendiente de Personalización.
- `TRUNCATE ... RESTART IDENTITY CASCADE` centralizado conserva los roles semilla y evita conflictos entre pruebas.
- En Razor, `@bind` ya agrega `onchange`; para efectos secundarios usa `@bind:after`.
- Cada contexto necesita su propio `MigrationsHistoryTable`; sin perfil de lanzamiento, usar `ASPNETCORE_ENVIRONMENT=Development` para cargar User Secrets.
- Cierre de ramas: validar y esperar confirmación explícita antes de commit/push; tras el merge a `develop`, hacer pull y crear la siguiente rama desde esa base.

## Próximos pasos

- Cerrar S2 con la revisión del usuario (commit/push solo tras confirmación) y completar la carga masiva (S3, pendiente de archivo de ejemplo).
- Completar CRM/clientes (HU-18 a HU-22) e implementar autenticación (HU-01) para retirar el usuario actual temporal.
