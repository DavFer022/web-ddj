---
titulo: Memoria del proyecto
descripcion: Memoria a corto plazo del estado actual del proyecto, Maximo ~50 lineas, resume o elimina lo que no sea relevante para el desarrollo de nuevas funcionalidades.
---

# Memoria del proyecto

## Estado actual

- Rama `feature/inventario`: HU-04 a HU-10 completadas; se añadieron PDF de compras, referencias FAC, gestión de categorías y formatos USD.
- Pruebas: 92 pasan con PostgreSQL aislado en una base `*_tests`; el build de la solución completa.
- UI migrada a **MudBlazor 9.12.0** con layout, tema propio y selectores con autocompletado (`MudAutocomplete`). Rutas: `/inventario` (solo dashboard y catálogo con botón FAB sticky), `/inventario/catalogo` (alta de categorías y artículos), `/inventario/proveedores`, `/inventario/compras` (con historial de compras), `/inventario/ventas`, `/inventario/consumos` y `/inventario/ajustes`.
- Pendiente: preparar el PR/cierre de las dos épicas de Inventario. Los demás módulos siguen con páginas placeholder y sin lógica de negocio.

## Decisiones y por qué

- Monolito modular con VSA: cada módulo es dueño de su esquema y `DbContext`; las FK cruzadas viven en `IntegracionDbContext`.
- MudBlazor se registra con `AddMudServices()`; el tema y los providers viven en el layout, y el CSS/JS se cargan desde `_content/MudBlazor`.
- La colaboración entre módulos usa `PublicApi` (`IAccesoPublicApi`, `IClientesPublicApi`, `IPersonalizacionPublicApi`); nunca se inyecta otro `DbContext`. El usuario actual sigue siendo temporal hasta HU-01.
- Stock calculado desde `detalle_movimiento_inventario`; las categorías definen el tipo de artículo y `stock_minimo` define bajo stock (0 es agotado).
- Proveedores usan `telefono_proveedor` (varios teléfonos, único por proveedor, máximo un principal); `proveedor.telefono` fue eliminado copiando los datos existentes.
- Compras: líneas repetidas del mismo artículo se consolidan sumando cantidades; el costo de referencia se actualiza por línea con el último costo pagado.
- Referencias de compras se generan con `compra_proveedor_referencia_seq` y formato `FAC-00001`; la migración adelanta la secuencia según referencias FAC preexistentes.
- El PDF de compra usa `window.print()` y el diálogo del navegador; no requiere una librería PDF.
- Las categorías se editan desde un diálogo; eliminar es baja lógica (`activo = false`) y se pueden reactivar.
- Los `MudAutocomplete` con entidades EF usan wrappers `record` al configurar `Strict="false"`, para reabrir opciones sin depender de igualdad por referencia.
- `AppSmokeTests` inyectan `DDJ_TEST_CONNECTION` mediante `ConfigureHostConfiguration` antes de que `Program` valide `DefaultConnection`; `InventarioModule` registra `IInventarioPublicApi` que consume Personalización.
- Ventas: precio fijo desde `producto.precio_venta`; la venta a crédito solo exige `cliente_id` (el cargo en cuenta se hará en HU-19).
- Consumo de insumos: solo órdenes `PENDIENTE` o `EN_PROCESO`; descuenta stock y guarda el costo vigente del insumo.
- Ajustes/mermas: notas obligatorias, roles `Admin`/`Trabajador`, merma solo para insumos y nunca deja stock negativo. Las devoluciones quedan fuera de alcance.
- `articulo` no guarda `tipo`: lo hereda de `categoria_articulo.tipo`; dashboard, ventas, consumos y mermas unen artículo con categoría.
- La migración `TipoCategoriaArticulo` es idempotente porque el cambio se había aplicado a mano en la base de desarrollo.
- Los movimientos de compra/venta/consumo/merma guardan snapshots de costo o precio para no alterar el histórico.
- Órdenes: `numero_orden` por secuencia; pago inicial >= 50% registrado como CARGO + PAGO vía `IClientesPublicApi`; si falla la cuenta, se compensa la orden.
- `PAGO` no referencia la orden por la restricción del MER: se vincula en `notas`; `total_final` no ajusta automáticamente el cargo.
- Cancelación: con consumos se retiene el pago inicial y el CARGO se ajusta; sin consumos se elige el monto retenido (0 anula el CARGO).
- Calendario: grilla mensual con alertas calculadas (vencida / próximos 7 días) desde `vence_en`.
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

## Próximos pasos

- Revisar y subir el PR de Inventario con HU-04 a HU-10 y las correcciones manuales.
- Integrar por separado los cambios de Personalización en su rama de módulo.
- Implementar autenticación (HU-01) para retirar el usuario actual temporal de `IAccesoPublicApi`.
