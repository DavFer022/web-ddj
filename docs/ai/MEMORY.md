---
titulo: Memoria del proyecto
descripcion: Memoria a corto plazo del estado actual del proyecto, Maximo ~50 lineas, resume o elimina lo que no sea relevante para el desarrollo de nuevas funcionalidades.
---

# Memoria del proyecto

## Estado actual

- Rama `feature/personalizacion`: HU-11, HU-13, HU-14, HU-15 y HU-16 completadas. Personalización tiene catálogo de técnicas, creación/edición de órdenes con pago inicial del 50%, calendario mensual con alertas, trazabilidad previsto vs consumido y cancelación con ajuste de cargo.
- Pruebas: 84 pasan con PostgreSQL aislado (`web_ddj_tests`). La app arranca en Development y `/personalizacion`, `/personalizacion/ordenes` y `/personalizacion/tecnicas` responden 200.
- Inventario (HU-04 a HU-10) sigue completado en `feature/inventario`.
- Pendiente: preparar el PR/cierre de las épicas. `Acceso` y `Clientes` siguen con páginas placeholder y sin lógica de negocio propia.

## Decisiones y por que

- Monolito modular con VSA: cada módulo es dueño de su esquema y `DbContext`; las FK cruzadas viven en `IntegracionDbContext`.
- MudBlazor se registra con `AddMudServices()`; el tema y los providers viven en el layout, y el CSS/JS se cargan desde `_content/MudBlazor`.
- La colaboración entre módulos usa `PublicApi` (`IAccesoPublicApi`, `IClientesPublicApi`, `IPersonalizacionPublicApi`); nunca se inyecta otro `DbContext`.
- El usuario actual es temporal: devuelve el primer usuario activo hasta que HU-01 implemente autenticación.
- Stock calculado desde `detalle_movimiento_inventario`: entradas suman, salidas restan; `stock_minimo` en `articulo` define bajo stock y 0 es agotado.
- Proveedores usan `telefono_proveedor` (varios teléfonos, único por proveedor, máximo un principal); `proveedor.telefono` fue eliminado copiando los datos existentes.
- Compras: líneas repetidas del mismo artículo se consolidan sumando cantidades; el costo de referencia se actualiza por línea con el último costo pagado.
- Ventas: precio fijo desde `producto.precio_venta`; la venta a crédito solo exige `cliente_id` (el cargo en cuenta se hará en HU-19).
- Consumo de insumos: solo órdenes `PENDIENTE` o `EN_PROCESO`; descuenta stock y guarda el costo vigente del insumo.
- Ajustes/mermas: notas obligatorias, roles `Admin`/`Trabajador`, merma solo para insumos y nunca deja stock negativo. Las devoluciones quedan fuera de alcance.
- `articulo` ya no guarda `tipo`: lo hereda de `categoria_articulo.tipo` (`PRODUCTO`/`INSUMO`). La categoría se filtra por tipo al dar de alta artículos y el hijo `producto`/`insumo` se crea según ese tipo.
- Dashboard, ventas, consumos y mermas determinan el subtipo uniendo artículo con su categoría.
- Migración `TipoCategoriaArticulo` es idempotente porque el cambio se había aplicado a mano en la base de desarrollo.
- Los movimientos de compra/venta/consumo/merma guardan snapshots de costo o precio para no alterar el histórico.
- Órdenes: `numero_orden` por secuencia; pago inicial >= 50% registrado como CARGO + PAGO vía `IClientesPublicApi`; como cada módulo tiene su conexión, la orden se guarda antes y se compensa (se elimina) si falla la cuenta.
- `PAGO` no referencia la orden (restricción del MER): el vínculo se guarda en `notas` con el id de la orden y así se calcula lo abonado por orden.
- Cancelación: con consumos se retiene el pago inicial y el CARGO se ajusta a ese monto; sin consumos se elige el monto retenido (0 anula el CARGO).
- `total_final` se guarda solo en la orden; no altera automáticamente la cuenta del cliente.
- Calendario: grilla mensual con alertas calculadas (vencida / próximos 7 días) desde `vence_en`.

## Aprendizajes y Errores a evitar

- Una transacción de una conexión no sirve en otra: los contextos que participan en una transacción deben compartir la conexión.
- La fixture de pruebas migra todos los contextos y al final Integración; por las FK cruzadas, las pruebas deben crear usuarios, clientes y órdenes reales.
- `TRUNCATE ... RESTART IDENTITY CASCADE` centralizado conserva los roles semilla y evita conflictos entre pruebas.
- En Razor, `@bind` ya agrega `onchange`; para efectos secundarios usa `@bind:after`.
- Cada contexto necesita su propio `MigrationsHistoryTable` dentro de su esquema.
- Sin perfil de lanzamiento, `dotnet run` arranca en Production y no carga User Secrets: usar `ASPNETCORE_ENVIRONMENT=Development`.

## Próximos pasos

- Revisar y subir el PR de Inventario y Personalización.
- Completar CRM y clientes (HU-18 a HU-22) en su rama de módulo.
- Implementar autenticación (HU-01) para retirar el usuario actual temporal de `IAccesoPublicApi`.
