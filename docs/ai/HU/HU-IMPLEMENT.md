---
titulo: Implentacion de HU
descripcion: Aqui se guardan las HU que se van a implementar en la siguiente iteracion. Se deben organizar por modulos, marcarlas como "En progreso" y luego "Completadas" cuando se finalicen.
reglas:
  - Solo se deben agregar HU que se van a implementar en la siguiente iteracion.
  - Ordenarlas por modulos y Epica (grupo de HU relacionadas)
  - Marcar el estado de cada HU y Epica como "En progreso" o "Completada" segun corresponda.
---

# Módulos

## Acceso de usuarios

Seguimiento detallado en `odd/tasks/acceso.md`. Rama `feature/acceso`, Propuesta A (ASP.NET Core Identity adaptado al esquema `acceso`).

### Épica: Autenticación y control de acceso

**Estado:** Completada (rama `feature/acceso`, sin commitear; validación en `odd/tasks/acceso.md`)

#### HU-01: Inicio y cierre de sesión

**Estado:** Completada (rama `feature/acceso`)

**Como** Usuario del sistema de la tienda **Quiero** iniciar y cerrar sesión con mi usuario/correo y contraseña **Para** acceder a los módulos del sistema.

- **Criterios de aceptación:**
  - Permite iniciar sesión con credenciales válidas de un `USUARIO` activo (`activo = true`).
  - Rechaza el acceso con credenciales inválidas o si el usuario está inactivo (`activo = false`), mostrando un mensaje claro sin exponer detalles sensibles.
  - Al cerrar sesión, invalida la sesión actual y redirige a `/login`.
  - Las rutas protegidas redirigen a `/login` cuando el usuario no está autenticado.

#### HU-02: Autorización por roles (Admin vs Usuarios)

**Estado:** Completada (rama `feature/acceso`)

**Como** admin del sitema de la tienda **Quiero** restringir operaciones críticas según el rol asignado al usuario **Para** evitar que usuarios sin permisos modifiquen configuraciones, usuarios o ajustes sensibles

- **Criterios de aceptación:**
  - Un usuario puede tener uno o más roles mediante `USUARIO_ROL`.
  - El usuario `Trabajador` pueden operar ventas, órdenes de servicio, consumos de insumos, cobros, catálogo de beneficios de fidelidad, ajustes manuales de inventario, gestionar clientes
  - Solo el rol `Admin` puede gestionar usuarios/roles, ademas de ver todo el sistema.
  - La restricción se valida tanto en la interfaz como en la lógica del servidor.

#### HU-03: Gestión de usuarios y baja lógica sin pérdida de trazabilidad

**Estado:** Completada (rama `feature/acceso`)

**Decisiones acordadas:** se protege al último `Admin` activo (no se puede desactivar ni quitar su rol `Admin`), de modo que el sistema nunca queda sin administración; la baja es lógica (`activo = false`) y conserva todas las FK históricas.

**Como** admin del sitema de la tienda **Quiero** crear usuarios, asignarles roles y desactivarlos a voluntad **Para** revocar su acceso sin perder el historial de ventas, movimientos u órdenes que registraron

- **Criterios de aceptación:**
  - No permite registrar dos usuarios con el mismo `correo`.
  - Desactivar un usuario (`activo = false`) conserva intactos sus registros históricos en `MOVIMIENTO_INVENTARIO`, `ORDEN_SERVICIO`, `MOVIMIENTO_CUENTA_CLIENTE` y `MOVIMIENTO_FIDELIDAD_CLIENTE`.
  - No permite desactivar ni quitar el rol `Admin`.

## Inventario

Planes y tasks detallados por HU pendiente en `docs/ai/HU/spec/`:

- `docs/ai/HU/spec/HU-05-proveedores.md`
- `docs/ai/HU/spec/HU-06-dashboard-inventario.md`
- `docs/ai/HU/spec/HU-07-compra-proveedor.md`
- `docs/ai/HU/spec/HU-08-venta-productos.md`
- `docs/ai/HU/spec/HU-09-consumo-insumos.md`
- `docs/ai/HU/spec/HU-10-ajustes-y-mermas.md`

### Épica: Catálogo de artículos, productos, insumos y proveedores

**Estado:** Completada (rama `feature/inventario`)

#### HU-04: Gestión de categorías y catálogo separado de productos e insumos

**Estado:** Completada (rama `feature/inventario`)

**Decisiones acordadas:** código manual y único (se normaliza a mayúsculas); unidad de lista fija (`UNIDAD`, `METRO`, `HOJA`, `ROLLO`, `ML`, `KG`, `LITRO`); SKU manual y único, obligatorio en PRODUCTO; una variante de talla/color es un artículo distinto; incluye pantalla básica en `Modules/Inventario/Pages`.

**Como** Ususario trabajador de la tienda **Quiero** registrar categorías (`CATEGORIA_ARTICULO`) y dar de alta artículos diferenciando si son `PRODUCTO` de venta o `INSUMO` de personalización **Para** mantener separados el catálogo comercial y el de taller compartiendo los datos base de `ARTICULO`

- **Criterios de aceptación:**
  - Todo registro crea un `ARTICULO` con `codigo` único, `nombre`, `unidad`, `tipo`, `costo_unitario`, `activo` y `categoria_id`.
  - Si es producto de venta, crea su registro hijo en `PRODUCTO` con `precio_venta > 0`.
  - Si es insumo de personalización, crea su registro hijo en `INSUMO` con su `descripcion`.
  - Un `ARTICULO` pertenece exactamente a `PRODUCTO` o a `INSUMO`, nunca a ambos.

#### HU-05: Gestión de proveedores y teléfonos de contacto

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador **Quiero** registrar y actualizar proveedores con sus teléfonos de contacto **Para** asociarlos a las compras de mercancía e insumos

- **Criterios de aceptación:**
  - Permite registrar `PROVEEDOR` segun modelo del MER y uno o varios registros en `TELEFONO`.
  - Permite desactivar un proveedor sin eliminar las compras históricas registradas en `MOVIMIENTO_INVENTARIO`.
  - No permite seleccionar proveedores inactivos en nuevas compras.

#### HU-06: Dashboard resumen de ambos inventarios

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador de la tienda **Quiero** visualizar un resumen separado del stock de productos de venta y del stock de insumos **Para** identificar existencias disponibles, artículos sin stock e insumos críticos para el taller

- **Criterios de aceptación:**
  - El stock actual de cada artículo se calcula a partir de `DETALLE_MOVIMIENTO_INVENTARIO` (entradas menos salidas más/menos ajustes).
  - Muestra vistas o filtros separados para `PRODUCTO` e `INSUMO`.
  - Destaca artículos agotados (`stock = 0`) o con bajo nivel de existencias.

### Épica: Movimientos de inventario y casos especiales

**Estado:** Completada (rama `feature/inventario`)

#### HU-07: Entrada de inventario por compra a proveedor

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador **Quiero** registrar una compra de proveedor que pueda incluir productos de venta, insumos o ambos en un mismo movimiento **Para** incrementar el stock y guardar el costo real pagado en esa compra

- **Criterios de aceptación:**
  - Crea un `MOVIMIENTO_INVENTARIO` con `tipo_movimiento = ENTRADA`, `motivo = COMPRA`, `proveedor_id` obligatorio y `registrado_por_usuario_id`.
  - Cada línea en `DETALLE_MOVIMIENTO_INVENTARIO` exige `cantidad > 0` y `costo_unitario >= 0`.
  - Permite incluir en el mismo movimiento tanto artículos de tipo `PRODUCTO` como `INSUMO` cuando provienen de la misma factura/compra.
  - Opcionalmente actualiza el `costo_unitario` de referencia en `ARTICULO` sin alterar el costo histórico de movimientos anteriores.

#### HU-08: Salida de inventario por venta de productos

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador **Quiero** registrar la salida por venta de productos al público **Para** descontar existencias del inventario comercial y conservar el precio de venta aplicado

- **Criterios de aceptación:**
  - Crea un `MOVIMIENTO_INVENTARIO` con `tipo_movimiento = SALIDA` y `motivo = VENTA` (con `cliente_id` opcional o requerido si es venta a crédito).
  - Rechaza la operación si alguna línea intenta vender un artículo cuyo subtipo sea `INSUMO`.
  - Rechaza la operación si la `cantidad` solicitada supera el stock disponible del `PRODUCTO`.
  - Guarda en `DETALLE_MOVIMIENTO_INVENTARIO` el `precio_unitario` vigente al momento de la venta (`proveedor_id` y `orden_servicio_id` deben ser nulos).

#### HU-09: Salida de inventario por consumo de insumos en una orden de servicio

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador **Quiero** registrar los insumos consumidos asociándolos a una orden de servicio **Para** descontar del inventario de taller exactamente lo utilizado en cada pedido

- **Criterios de aceptación:**
  - Crea un `MOVIMIENTO_INVENTARIO` con `tipo_movimiento = SALIDA`, `motivo = CONSUMO` y `orden_servicio_id` obligatorio (`proveedor_id` nulo).
  - Rechaza el movimiento si se intenta consumir un artículo de subtipo `PRODUCTO`.
  - Rechaza el movimiento si la cantidad a consumir supera el stock actual del `INSUMO`.

#### HU-10: Ajustes de inventario, mermas de taller

**Estado:** Completada (rama `feature/inventario`)

**Como** Usuario trabajador de la tienda **Quiero** registrar ajustes de inventario, mermas por pruebas/errores de estampado **Para** cuadrar el stock físico con el sistema dejando constancia del motivo y las notas

- **Criterios de aceptación:**
  - Todo movimiento con `motivo = AJUSTE` o `MERMA` exige `notas` obligatorias explicando la causa y que el usuario tenga rol autorizado.
  - Si una merma ocurre durante la ejecución de un pedido (ej. papel DTF o sublimación dañado), permite vincular el consumo adicional a la `ORDEN_SERVICIO` sin alterar el precio cobrado al cliente.
  - Ningún ajuste de salida puede dejar el stock resultante de un artículo en negativo.

## Servicios de personalización

Planes y tasks detallados por HU en `docs/ai/HU/spec/`:

- `docs/ai/HU/spec/HU-11-tecnicas-personalizacion.md`
- `docs/ai/HU/spec/HU-13-ordenes-servicio.md`
- `docs/ai/HU/spec/HU-14-calendario-pedidos.md`
- `docs/ai/HU/spec/HU-15-prenda-cliente-y-consumos.md`
- `docs/ai/HU/spec/HU-16-cancelacion-orden.md`

### Épica: Técnicas de personalización

**Estado:** Completada (rama `feature/personalizacion`)

#### HU-11: Catálogo de técnicas de personalización

**Estado:** Completada (rama `feature/personalizacion`)

**Decisiones acordadas:** CRUD de `TECNICA_PERSONALIZACION` (crear, editar, activar/desactivar) con nombre único (sin distinguir mayúsculas/minúsculas).

**Como** Usuario trabajador **Quiero** gestionar las técnicas de personalización (`TECNICA_PERSONALIZACION`) **Para** almacenar todos los servicios que ofrecemos.

- **Criterios de aceptación:**
  - Permite crear, editar y activar/desactivar técnicas (sublimación, DTF, vinil textil, etc.) con nombre único.

### Épica: Gestión de órdenes de servicio, planillas y calendario

**Estado:** Completada (rama `feature/personalizacion`)

#### HU-13: Creación, edición y cambio de estado de órdenes de servicio

**Estado:** Completada (rama `feature/personalizacion`)

**Decisiones acordadas:** `numero_orden` autogenerado por secuencia (`OS-000001`); al crear la orden se exige un pago inicial `>= 50%` del `total_cotizado` registrando de forma atómica el `CARGO` y el `PAGO` inicial en `MOVIMIENTO_CUENTA_CLIENTE` mediante `IClientesPublicApi`; las líneas de detalle solo se pueden editar cuando la orden está en `PENDIENTE` o `EN_PROCESO`.

**Como** Usuario trabajador **Quiero** crear, editar y actualizar el estado de las órdenes de servicio (`ORDEN_SERVICIO`) con sus detalles (`DETALLE_ORDEN_SERVICIO`) y técnicas por línea (`LINEA_ORDEN_TECNICA`) **Para** controlar el trabajo de personalización desde el pedido hasta la entrega

- **Criterios de aceptación:**
  - Toda orden genera un `numero_orden` único y autoincrementar, requiere `cliente_id`, `creado_por_usuario_id`, fecha de solicitud (`solicitado_en`), fecha de entrega (`vence_en`) y al menos una línea en `DETALLE_ORDEN_SERVICIO`.
  - Para formalizar la orden de servicio es obligatorio registrar un pago inicial ("inicial") de **mínimo el 50% del valor del servicio** (`total_cotizado`), registrando el `CARGO` de la orden y el `PAGO` inicial en `MOVIMIENTO_CUENTA_CLIENTE`.
  - Cada línea de detalle puede asociarse a una o más técnicas activas mediante `LINEA_ORDEN_TECNICA`.
  - Permite avanzar por estados (`PENDIENTE`, `EN_PROCESO`, `LISTO`, `ENTREGADO`, `CANCELADO`).

#### HU-14: Calendario de pedidos actuales y alertas de vencimiento

**Estado:** Completada (rama `feature/personalizacion`)

**Decisiones acordadas:** grilla mensual interactiva por fecha de entrega (`vence_en`) acompañada de tarjetas superiores de alertas (órdenes vencidas no entregadas y órdenes que vencen en los próximos 7 días).

**Como** empleado del taller **Quiero** visualizar los pedidos en un calendario por fecha de entrega (`vence_en`) **Para** priorizar la carga de trabajo diaria y detectar pedidos próximos a vencer o atrasados

- **Criterios de aceptación:**
  - Muestra las órdenes activas ubicadas según su fecha `vence_en`, diferenciando visualmente su `estado`.
  - Resalta las órdenes vencidas aún no entregadas y las que vencen en los proximos 7 dias.

### Épica: Casos especiales de personalización

**Estado:** Completada (rama `feature/personalizacion`)

#### ❗ HU-15: Prenda aportada por el cliente y diferencia entre insumo previsto vs consumido

**Estado:** Completada (rama `feature/personalizacion`)

**Decisiones acordadas:** permite líneas con `insumo_id` opcional o insumo previsto y notas de la prenda recibida del cliente; consulta por `IInventarioPublicApi` los movimientos reales de `CONSUMO`/`MERMA` de la orden para comparar previsto vs consumido; al cerrar la orden (`LISTO`/`ENTREGADO`) permite definir `total_final` conservando `total_cotizado` únicamente en `ORDEN_SERVICIO` (sin modificar automáticamente la cuenta del cliente).

**Como** Usuario Trabajador **Quiero** registrar órdenes donde el cliente trae su propia prenda o donde el consumo real de insumos difiere de lo previsto y el `total_final` cambia respecto al `total_cotizado` **Para** reflejar cambios de último momento sin perder la cotización original ni la trazabilidad de insumos

- **Criterios de aceptación:**
  - Permite registrar líneas de servicio sobre prendas del cliente especificando en `DETALLE_ORDEN_SERVICIO` el insumo de personalización requerido y notas de la prenda recibida.
  - El sistema separa lo planificado en `DETALLE_ORDEN_SERVICIO` de lo efectivamente descontado en `MOVIMIENTO_INVENTARIO` (`motivo = CONSUMO`), permitiendo registrar más de un consumo para una misma orden.
  - Permite actualizar `total_final` al cerrar la orden conservando `total_cotizado` para comparar variaciones de precio.

#### HU-16: Cancelación de orden de servicio con consumo de insumos ya realizado

**Estado:** Completada (rama `feature/personalizacion`)

**Decisiones acordadas:** al cancelar una orden con consumo/merma en inventario, no se revierten automáticamente los insumos, se retiene el pago inicial abonado y se actualiza el monto del `CARGO` de la orden en `MOVIMIENTO_CUENTA_CLIENTE` al monto retenido (con nota de auditoría) para que el cliente quede con deuda 0 por esa orden; si no tiene consumo de insumos, permite elegir monto a retener (`> 0` actualiza el `CARGO` a ese monto; `0` elimina/anula el `CARGO` dejando el pago inicial a favor del cliente).

**Como** Usuario trabajador **Quiero** gestionar la cancelación de una orden de servicio que ya cuenta con su pago inicial (>= 50%) y que puede haber tenido consumo de insumos **Para** definir qué ocurre con los materiales usados, el saldo pendiente y el anticipo abonado por el cliente

- **Criterios de aceptación:**
  - Como toda orden formalizada exige un pago inicial mínimo del 50%, la orden ya cuenta con su `CARGO` y al menos el 50% registrado como `PAGO` en `MOVIMIENTO_CUENTA_CLIENTE`.
  - Si la orden ya tiene movimientos de `CONSUMO` o `MERMA` asociados, el sistema advierte al usuario y no revierte automáticamente los insumos ya utilizados (salvo que se registre explícitamente una entrada por reingreso de material no usado).
  - Al cancelar una orden con consumo de insumos ya realizado, se retiene el pago inicial (>= 50%) para cubrir los costos ejecutados y se ajusta/compensa el `CARGO` de la orden en `MOVIMIENTO_CUENTA_CLIENTE` por el saldo restante no ejecutado, de modo que el cliente no quede con deuda pendiente.
  - Si la orden se cancela antes de iniciar proceso y sin consumo de insumos, permite definir si se retiene parcial/totalmente el inicial o si se anula el cargo dejando el monto abonado a favor/reembolsado.

## CRM y clientes

### Épica: Gestión de clientes y cuenta corriente (deudas y pagos)

**Estado:** Completada (rama `feature/clientes`)

#### HU-18: Gestión de clientes y consulta de ficha integral

**Estado:** Completada (rama `feature/clientes`)

**Como** Usuario trabajador **Quiero** registrar, editar, buscar clientes y consultar su ficha histórica **Para** tener a mano sus datos de contacto, órdenes de servicio, compras, saldo deudor y puntos de fidelidad

- **Criterios de aceptación:**
  - Permite dar de alta y editar registros en `CLIENTE` (`nombre`, `apellido`, `correo`, `telefono`, `activo`).
  - Permite buscar clientes por nombre, apellido, teléfono o correo.
  - La ficha del cliente muestra su saldo pendiente actual (calculado desde `MOVIMIENTO_CUENTA_CLIENTE`) y su saldo de puntos (calculado desde `MOVIMIENTO_FIDELIDAD_CLIENTE`).

#### HU-19: Registro de cargos y pagos de deudas del cliente

**Estado:** Completada (rama `feature/clientes`)

**Como** Usuario trabajador **Quiero** registrar cargos por orden de servicio y pagos realizados por el cliente en `MOVIMIENTO_CUENTA_CLIENTE` **Para** llevar el control exacto de cuánto debe cada cliente y cómo va abonando

- **Criterios de aceptación:**
  - En todo `MOVIMIENTO_CUENTA_CLIENTE`, `monto` es siempre positivo (`monto > 0`).
  - Si `tipo_movimiento = CARGO`, debe referenciar exactamente una `orden_servicio_id` o un `movimiento_inventario_id` (venta), nunca ambos.
  - Si `tipo_movimiento = PAGO`, no referencia orden ni movimiento de inventario, y exige `metodo_pago` (efectivo, transferencia, pago móvil, etc.).
  - El saldo pendiente del cliente se calcula dinámicamente como `suma(CARGO) - suma(PAGO)`.

#### HU-20: Pago inicial mínimo del 50%, abonos parciales, pagos con múltiples métodos y control de sobrepago

**Estado:** Completada (rama `feature/clientes`)

**Como** Usuario trabajador **Quiero** registrar el pago inicial mínimo del 50% al formalizar una orden, abonos parciales en distintas fechas o un pago dividido en dos métodos de pago, evitando cobros mayores a la deuda **Para** cumplir la regla de inicial obligatorio y adaptarme a la forma real en que pagan los clientes sin descuadrar su cuenta

- **Criterios de aceptación:**
  - Al formalizar una `ORDEN_SERVICIO`, valida que el pago inicial registrado sea como mínimo el 50% del valor del servicio.
  - Permite registrar múltiples movimientos `PAGO` parciales a lo largo del tiempo para ir amortizando el saldo restante del cliente.
  - Si el cliente paga una parte en efectivo y otra por transferencia, permite registrarlo como movimientos de pago separados con su respectivo `metodo_pago` y `referencia`.
  - Rechaza o solicita confirmación expresa si un `PAGO` supera el saldo pendiente actual del cliente, salvo que se registre simultáneamente el cargo correspondiente.

### Épica: Fidelización y beneficios de clientes

**Estado:** Completada (rama `feature/clientes`)

#### HU-21: Catálogo de beneficios y acumulación/canje de puntos

**Estado:** Completada (rama `feature/clientes`)

**Como** Usuario trabajador **Quiero** configurar beneficios para clientes fieles (`BENEFICIO_FIDELIDAD`) y registrar la acumulación o el canje de puntos (`MOVIMIENTO_FIDELIDAD_CLIENTE`) **Para** premiar las compras frecuentes e incentivar que los clientes vuelvan

- **Criterios de aceptación:**
  - Permite crear, editar y activar/desactivar beneficios en `BENEFICIO_FIDELIDAD` con su `costo_puntos > 0`.
  - Al acumular puntos se registra un `MOVIMIENTO_FIDELIDAD_CLIENTE` con `variacion_puntos > 0` y su `motivo`.
  - Al canjear un beneficio activo se registra un movimiento con `variacion_puntos < 0` igual al `costo_puntos` del beneficio y su `beneficio_fidelidad_id`.
  - Rechaza el canje si el saldo calculado de puntos del cliente es menor al `costo_puntos` requerido o si el beneficio está inactivo.

#### HU-22: Reversión o ajuste de puntos por anulación o corrección

**Estado:** Completada (rama `feature/clientes`)

**Como** trabajador de la tienda **Quiero** registrar un ajuste o reversión en los puntos de fidelidad de un cliente cuando se anula una venta/orden o se aplicó un canje por error **Para** mantener el saldo de puntos consistente sin borrar el historial de movimientos

- **Criterios de aceptación:**
  - No se eliminan filas previas de `MOVIMIENTO_FIDELIDAD_CLIENTE`; toda corrección se registra como un nuevo movimiento compensatorio (`variacion_puntos` positivo o negativo) con `motivo` obligatorio y el `registrado_por_usuario_id`.

## Extras de Inventario

#### HU: Imprimir reporte en PDF de compras

**Estado:** Completada en `feature/inventario-extras`; el usuario confirmó que funciona.

**Como** trabajador de la tienda **Quiero** poder imprimir un reporte de las compras de productos e insumos realizadas y almacenadas en la bbdd con un formato facil de leer **Para** controlar cuales han sido las compras.

- Seguir el formato del reporte.
- Permitir filtros por rango de fechas.

Desde **Inventario → Compras → Reporte de compras**, selecciona las fechas y pulsa **Aplicar filtro**. El reporte incluye ambos días en la hora local del servidor, empieza con el mes en curso y muestra las líneas de productos e insumos, los costos históricos y el total en USD.

Usa **Imprimir / guardar PDF** para abrir el diálogo del navegador. La vista reutiliza el formato de impresión de compras individuales; no incluye los controles del filtro en el documento impreso.

#### HU: Agregar una visualuizacion de qr con la informacion del producto

**Estado:** Reabierta en `feature/inventario-extras`; cambios implementados, revisión visual pendiente.

**Como** trabajador de la tienda **Quiero** Escanear el qr con la informacion de un producto de venta **Para** ver la informacion de manera rapida.

- El sistema debe generar un qr con la info del producto que se pueda imprimir para pegarlo en la etiqueta del producto y consultar su precio (principalmente).
- Lo va a escanear con el telefono y se va a mostrar en texto plano, en forma de tabla.

Desde **Inventario → Etiquetas QR**, elige un producto activo y pulsa **Ver etiqueta**. Debe abrirse un modal con solo el código QR y un botón para imprimir; el QR conserva el texto tabular con nombre, código, SKU y precio en USD para mostrarlo al escanearlo. La paleta clara de la aplicación debe mantenerse estable después de cerrar la vista previa de impresión. El reporte de compras queda sin cambios.
