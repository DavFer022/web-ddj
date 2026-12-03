---
titulo: Backlog de Historias de Usuario (HU)
descripcion: Archivo de todas las HU del proyecto, para ser usado por los agentes de IA. No es la implementacion final, solo una coleccion para organizar el trabajo futuro. Cuando se vaya a implementar una HU, se debe pasar al archivo HU-IMPLEMENT.md y borrar de este archivo esa HU.
---

# Módulos

Las notas marcadas con ❗ son casos especiales que requieren un estudio o decisiones de diseño antes de implementar.

## Acceso de usuarios

### Épica: Autenticación y control de acceso

#### HU-01: Inicio y cierre de sesión

**Como** Usuario del sistema de la tienda **Quiero** iniciar y cerrar sesión con mi usuario/correo y contraseña **Para** acceder a los módulos del sistema.

- **Criterios de aceptación:**
  - Permite iniciar sesión con credenciales válidas de un `USUARIO` activo (`activo = true`).
  - Rechaza el acceso con credenciales inválidas o si el usuario está inactivo (`activo = false`), mostrando un mensaje claro sin exponer detalles sensibles.
  - Al cerrar sesión, invalida la sesión actual y redirige a `/login`.
  - Las rutas protegidas redirigen a `/login` cuando el usuario no está autenticado.

#### HU-02: Autorización por roles (Admin vs Usuarios)

**Como** admin del sitema de la tienda **Quiero** restringir operaciones críticas según el rol asignado al usuario **Para** evitar que usuarios sin permisos modifiquen configuraciones, usuarios o ajustes sensibles

- **Criterios de aceptación:**
  - Un usuario puede tener uno o más roles mediante `USUARIO_ROL`.
  - El usuario `Trabajador` pueden operar ventas, órdenes de servicio, consumos de insumos, cobros, catálogo de beneficios de fidelidad, ajustes manuales de inventario, gestionar clientes
  - Solo el rol `Admin` puede gestionar usuarios/roles, ademas de ver todo el sistema.
  - La restricción se valida tanto en la interfaz como en la lógica del servidor.

#### HU-03: Gestión de usuarios y baja lógica sin pérdida de trazabilidad

**Como** admin del sitema de la tienda **Quiero** crear usuarios, asignarles roles y desactivarlos a voluntad **Para** revocar su acceso sin perder el historial de ventas, movimientos u órdenes que registraron

- **Criterios de aceptación:**
  - No permite registrar dos usuarios con el mismo `correo`.
  - Desactivar un usuario (`activo = false`) conserva intactos sus registros históricos en `MOVIMIENTO_INVENTARIO`, `ORDEN_SERVICIO`, `MOVIMIENTO_CUENTA_CLIENTE` y `MOVIMIENTO_FIDELIDAD_CLIENTE`.
  - No permite desactivar ni quitar el rol `Admin`.

---

## Servicios de personalización

### Épica: Técnicas y presupuestación

#### ❗ HU-12: calculadora de presupuesto al cliente

**Como** Usuario trabajador **Quiero** usar una calculadora de presupuestos combinando insumos, cantidades y técnicas **Para** darle una cotización inmediata al cliente antes de confirmar o crear la orden de servicio

- **Criterios de aceptación:**
  - La calculadora permite agregar una o varias líneas con descripción, cantidad, insumo estimado, una o varias técnicas y precio unitario para obtener el total cotizado.
  - Calcular un presupuesto no descuenta inventario ni genera cargos en cuenta hasta que el cliente confirme y se convierta en `ORDEN_SERVICIO`.

### Épica: Casos especiales de personalización y notificaciones

#### ❗ HU-17: Notificaciones a usuarios y clientes

**Como** Usuario trabajador **Quiero** que el sistema genere y registre notificaciones (`NOTIFICACION`) para usuarios internos y clientes a traves de WhatsApp, mensajes de texto o correos electrónicos **Para** avisar sobre pedidos próximos a vencer, cambios de asignación o pedidos listos para retirar

- **Criterios de aceptación:**
  - Toda `NOTIFICACION` apunta exactamente a un destinatario: `usuario_id` (exclusivo) o `cliente_id` (exclusivo), nunca ambos ni ninguno.
  - Registra `canal`, `estado` (`PENDIENTE`, `ENVIADA`, `LEIDA`, `FALLIDA`) y las marcas de tiempo `creado_en`, `enviado_en` y `leido_en`.
  - Los usuarios pueden ver sus notificaciones pendientes y marcarlas como leídas.

---

## CRM y clientes

### Épica: Gestión de clientes y cuenta corriente (deudas y pagos)

#### HU-18: Gestión de clientes y consulta de ficha integral

**Como** Usuario trabajador **Quiero** registrar, editar, buscar clientes y consultar su ficha histórica **Para** tener a mano sus datos de contacto, órdenes de servicio, compras, saldo deudor y puntos de fidelidad

- **Criterios de aceptación:**
  - Permite dar de alta y editar registros en `CLIENTE` (`nombre`, `apellido`, `correo`, `telefono`, `activo`).
  - Permite buscar clientes por nombre, apellido, teléfono o correo.
  - La ficha del cliente muestra su saldo pendiente actual (calculado desde `MOVIMIENTO_CUENTA_CLIENTE`) y su saldo de puntos (calculado desde `MOVIMIENTO_FIDELIDAD_CLIENTE`).

#### HU-19: Registro de cargos y pagos de deudas del cliente

**Como** Usuario trabajador **Quiero** registrar cargos por orden de servicio y pagos realizados por el cliente en `MOVIMIENTO_CUENTA_CLIENTE` **Para** llevar el control exacto de cuánto debe cada cliente y cómo va abonando

- **Criterios de aceptación:**
  - En todo `MOVIMIENTO_CUENTA_CLIENTE`, `monto` es siempre positivo (`monto > 0`).
  - Si `tipo_movimiento = CARGO`, debe referenciar exactamente una `orden_servicio_id` o un `movimiento_inventario_id` (venta), nunca ambos.
  - Si `tipo_movimiento = PAGO`, no referencia orden ni movimiento de inventario, y exige `metodo_pago` (efectivo, transferencia, pago móvil, etc.).
  - El saldo pendiente del cliente se calcula dinámicamente como `suma(CARGO) - suma(PAGO)`.

#### HU-20: Pago inicial mínimo del 50%, abonos parciales, pagos con múltiples métodos y control de sobrepago

**Como** Usuario trabajador **Quiero** registrar el pago inicial mínimo del 50% al formalizar una orden, abonos parciales en distintas fechas o un pago dividido en dos métodos de pago, evitando cobros mayores a la deuda **Para** cumplir la regla de inicial obligatorio y adaptarme a la forma real en que pagan los clientes sin descuadrar su cuenta

- **Criterios de aceptación:**
  - Al formalizar una `ORDEN_SERVICIO`, valida que el pago inicial registrado sea como mínimo el 50% del valor del servicio.
  - Permite registrar múltiples movimientos `PAGO` parciales a lo largo del tiempo para ir amortizando el saldo restante del cliente.
  - Si el cliente paga una parte en efectivo y otra por transferencia, permite registrarlo como movimientos de pago separados con su respectivo `metodo_pago` y `referencia`.
  - Rechaza o solicita confirmación expresa si un `PAGO` supera el saldo pendiente actual del cliente, salvo que se registre simultáneamente el cargo correspondiente.

### Épica: Fidelización y beneficios de clientes

#### HU-21: Catálogo de beneficios y acumulación/canje de puntos

**Como** Usuario trabajador **Quiero** configurar beneficios para clientes fieles (`BENEFICIO_FIDELIDAD`) y registrar la acumulación o el canje de puntos (`MOVIMIENTO_FIDELIDAD_CLIENTE`) **Para** premiar las compras frecuentes e incentivar que los clientes vuelvan

- **Criterios de aceptación:**
  - Permite crear, editar y activar/desactivar beneficios en `BENEFICIO_FIDELIDAD` con su `costo_puntos > 0`.
  - Al acumular puntos se registra un `MOVIMIENTO_FIDELIDAD_CLIENTE` con `variacion_puntos > 0` y su `motivo`.
  - Al canjear un beneficio activo se registra un movimiento con `variacion_puntos < 0` igual al `costo_puntos` del beneficio y su `beneficio_fidelidad_id`.
  - Rechaza el canje si el saldo calculado de puntos del cliente es menor al `costo_puntos` requerido o si el beneficio está inactivo.

#### HU-22: Reversión o ajuste de puntos por anulación o corrección

**Como** trabajador de la tienda **Quiero** registrar un ajuste o reversión en los puntos de fidelidad de un cliente cuando se anula una venta/orden o se aplicó un canje por error **Para** mantener el saldo de puntos consistente sin borrar el historial de movimientos

- **Criterios de aceptación:**
  - No se eliminan filas previas de `MOVIMIENTO_FIDELIDAD_CLIENTE`; toda corrección se registra como un nuevo movimiento compensatorio (`variacion_puntos` positivo o negativo) con `motivo` obligatorio y el `registrado_por_usuario_id`.

#### HU: Imprimir reporte en pdf de compras

**Como** trabajador de la tienda **Quiero** poder imprimir un reporte de las compras de productos e insumos realizadas y almacenadas en la bbdd con un formato facil de leer **Para** controlar cuales han sido las compras.

- **Criterios de aceptación:**
  - Seguir el formato del reporte.
  - Permitir filtros por rango de fechas

#### HU: Agendar y ver ordenes de Servicio desde el Calendario

**Como** trabajador de la tienda **Quiero** poder clickear en un dia del calendario y tener la opcion de agendar una orden de servicio y/o ver los que ya estan agendados **Para** agilizar la agenda tanto para ver como para crear otros.

- **Criterios de aceptación:**
  - Agregar un boton flotante desactivado que lleve a realizar una orden de servicio
  - Al hacer click en un dia del calendario se debe de seleccionar y habilitar el boton de crear orden
  - Ver detalle de las Ordenes ya registradas

#### HU: Agregar carga masiva desde una hoja de calculo

**Como** trabajador de la tienda **Quiero** Subir un archivo de hoja de calculo de google con todos las secciones y productos registrados previamente **Para** no tener que llenar la bbdd manualmente con los datos que teniamos registrados.

- **Criterios de aceptación:**
  - subir el archivo y que distinga las columnas (producto, categoria, sku si tiene etc) y llene la bbdd con los datos correctos
  - Evitar duplicaciones en datos
  - Si hay errores de subida guardarlos, reportarlos y decir que cambiar para que funcione
  - El archivo tiene distintas paginas, buscar que datos se guardan en cada una y extraerlos de ahi

#### HU: Agregar una visualuizacion de qr con la informacion del producto

**Como** trabajador de la tienda **Quiero** Escanear el qr con la informacion de un producto de venta **Para** ver la informacion de manera rapida

- **Criterios de aceptación:**
  - El sistema debe generar un qr con la info del producto que se pueda imprimir para pegarlo en la etiqueta del producto y consultar su precio (principalmente)
  - Lo va a escanear con el telefono y se va a mostrar en texto plano, en forma de tabla
