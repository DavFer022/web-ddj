---
descripcion: Arquitectura de carpetas, tablas y relaciones del proyecto. Formato de tabla, columnas: nombre, tipo, descripción, relaciones. Organizado por modulos (features) y entidades.
---

# Arquitectura de carpetas, tablas y relaciones

## Estructura de carpetas

```text
src/SistemaDDJ.Web/
  Modules/
    _Imports.razor
    Acceso/            (esquema: acceso)
    Inventario/        (esquema: inventario)
    Personalizacion/   (esquema: personalizacion)
    Clientes/          (esquema: clientes)
    Notificaciones/    (esquema: notificaciones)
      <Modulo>Module.cs     punto de registro (Add<Modulo>Module)
      PublicApi/            contratos para otros módulos (DTOs/records)
      Entities/             entidades del módulo
      Data/                 <Modulo>DbContext, Configurations/, Migrations/
      Features/             un caso de uso por carpeta (vertical slice)
      Pages/                componentes Razor del módulo
  Infrastructure/
    Persistence/
      PersistenceExtensions.cs   convenciones de nombres y reglas de FK
      PersistenceRegistration.cs registro de DbContext por módulo
      DatabaseMigrator.cs        orden único de migraciones para el host de escritorio y las pruebas
      DevelopmentDataSeeder.cs   datos de prueba (solo Development)
      Integracion/               IntegracionDbContext y migraciones de FK entre esquemas
  Components/           shell de la aplicación (layout, rutas, páginas genéricas)
    Theme/              tema global de MudBlazor
    Shared/             componentes reutilizables de la interfaz
  DdjWebApplication.cs  creación del host web reutilizable (Program.cs solo lo arranca)
src/SistemaDDJ.Desktop/  host WinForms + WebView2; PostgreSQL portable; respaldo previo a migraciones
deploy/                  prepare.ps1, publish.ps1 e instalador Inno Setup (SistemaDDJ.iss)
```

## Contratos entre módulos

- `Acceso/PublicApi/IAccesoPublicApi`: valida usuarios activos y roles, y expone el usuario autenticado actual a partir del `ClaimsPrincipal` (ASP.NET Core Identity).
- `Clientes/PublicApi/IClientesPublicApi`: consulta clientes activos para ventas y operaciones de otros módulos.
- `Personalizacion/PublicApi/IPersonalizacionPublicApi`: consulta órdenes existentes, estados que admiten consumo y órdenes abiertas.
- Los consumidores solo usan estos contratos y nunca inyectan el `DbContext` de otro módulo.

## Orden de migración

1. Un contexto por módulo: `AccesoDbContext`, `InventarioDbContext`, `PersonalizacionDbContext`, `ClientesDbContext`, `NotificacionesDbContext`.
2. `IntegracionDbContext` al final: crea las claves foráneas que cruzan esquemas.

## Reglas de identificadores

- `int` autoincremental: `USUARIO`, `ROL`, `CATEGORIA_ARTICULO`, `ARTICULO`, `PRODUCTO`, `INSUMO`, `PROVEEDOR`, `DETALLE_MOVIMIENTO_INVENTARIO`, `DETALLE_ORDEN_SERVICIO`, `TECNICA_PERSONALIZACION`, `BENEFICIO_FIDELIDAD`, `MARCA_PRODUCTO`, `TALLA_PRODUCTO`, `COLOR_PRODUCTO`, `GENERO_PRODUCTO`.
- `uuid` UUIDv7: `CLIENTE`, `MOVIMIENTO_INVENTARIO`, `ORDEN_SERVICIO`, `MOVIMIENTO_CUENTA_CLIENTE`, `MOVIMIENTO_FIDELIDAD_CLIENTE`, `NOTIFICACION`.

## Módulo Acceso (esquema `acceso`)

`AccesoDbContext` hereda de `IdentityDbContext<Usuario, Rol, int>`: `Usuario` extiende `IdentityUser<int>` y `Rol` extiende `IdentityRole<int>`, conservando `usuario.id` (`int` autoincremental), `correo`, `rol.id` y `usuario_rol` para no alterar las FK de integración. Las columnas de Identity (`user_name`, `normalized_user_name`, `correo_normalizado`, `password_hash`, `security_stamp`, `concurrency_stamp`, `email_confirmed`, `phone_number`, `phone_number_confirmed`, `two_factor_enabled`, `lockout_end`, `lockout_enabled`, `access_failed_count` en `usuario`; `normalized_name`, `concurrency_stamp` en `rol`) y las tablas auxiliares `usuario_claim`, `usuario_login`, `usuario_token` y `rol_claim` se mapean dentro del esquema `acceso`. La autenticación usa la cookie de `IdentityConstants.ApplicationScheme` y el `SignInManager` valida `activo` en cada petición; la baja es lógica (`activo = false`) y nunca borra filas.

| Tabla | Columna | Tipo | Descripción | Relaciones |
|---|---|---|---|---|
| usuario | id | int PK | Identificador del usuario | Referenciado por inventario, personalizacion, clientes y notificaciones |
| usuario | correo | varchar(255) UK | Correo de acceso, único (`Email` de Identity) | |
| usuario | nombre_visible | varchar(100) | Nombre mostrado en la aplicación | |
| usuario | activo | boolean | Indica si puede operar; `false` es baja lógica | |
| usuario | creado_en | timestamptz | Fecha de creación | |
| rol | id | int PK | Identificador del rol | |
| rol | nombre | varchar(50) UK | `Admin` o `Trabajador` (datos semilla) | |
| usuario_rol | usuario_id | int PK, FK | Usuario asignado (`UserId` de `IdentityUserRole<int>`) | → usuario |
| usuario_rol | rol_id | int PK, FK | Rol asignado (`RoleId` de `IdentityUserRole<int>`) | → rol |

## Módulo Clientes (esquema `clientes`)

| Tabla | Columna | Tipo | Descripción | Relaciones |
|---|---|---|---|---|
| cliente | id | uuid PK | Identificador del cliente | ← movimiento_cuenta_cliente, movimiento_fidelidad_cliente, orden_servicio, movimiento_inventario, notificacion |
| cliente | nombre | varchar(100) | Nombre | |
| cliente | apellido | varchar(100) | Apellido (opcional) | |
| cliente | correo | varchar(255) | Correo (opcional) | |
| cliente | telefono | varchar(30) | Teléfono (opcional) | |
| cliente | activo | boolean | Baja lógica | |
| cliente | creado_en | timestamptz | Fecha de alta | |
| beneficio_fidelidad | id | int PK | Identificador del beneficio | ← movimiento_fidelidad_cliente |
| beneficio_fidelidad | nombre | varchar(100) | Nombre del beneficio | |
| beneficio_fidelidad | descripcion | text | Descripción (opcional) | |
| beneficio_fidelidad | costo_puntos | int | Puntos requeridos, mayor que 0 | |
| beneficio_fidelidad | activo | boolean | Disponible para canje | |
| movimiento_cuenta_cliente | id | uuid PK | Identificador del movimiento | |
| movimiento_cuenta_cliente | tipo_movimiento | varchar(20) | `CARGO` o `PAGO` | |
| movimiento_cuenta_cliente | monto | numeric(18,2) | Monto positivo | |
| movimiento_cuenta_cliente | metodo_pago | varchar(50) | Obligatorio en PAGO | |
| movimiento_cuenta_cliente | referencia | varchar(100) | Número de transacción (opcional) | |
| movimiento_cuenta_cliente | ocurrido_en | timestamptz | Fecha del movimiento | |
| movimiento_cuenta_cliente | notas | text | Observaciones | |
| movimiento_cuenta_cliente | cliente_id | uuid FK | Cliente titular | → cliente |
| movimiento_cuenta_cliente | orden_servicio_id | uuid FK | Orden que origina el CARGO | → personalizacion.orden_servicio (integración) |
| movimiento_cuenta_cliente | movimiento_inventario_id | uuid FK | Venta que origina el CARGO | → inventario.movimiento_inventario (integración) |
| movimiento_cuenta_cliente | registrado_por_usuario_id | int FK | Usuario que registró el movimiento | → acceso.usuario (integración) |
| movimiento_fidelidad_cliente | id | uuid PK | Identificador del movimiento | |
| movimiento_fidelidad_cliente | variacion_puntos | int | Puntos ganados (positivo) o canjeados (negativo), distinto de 0 | |
| movimiento_fidelidad_cliente | motivo | varchar(200) | Motivo obligatorio | |
| movimiento_fidelidad_cliente | ocurrido_en | timestamptz | Fecha del movimiento | |
| movimiento_fidelidad_cliente | cliente_id | uuid FK | Cliente | → cliente |
| movimiento_fidelidad_cliente | beneficio_fidelidad_id | int FK | Beneficio canjeado (opcional) | → beneficio_fidelidad |
| movimiento_fidelidad_cliente | registrado_por_usuario_id | int FK | Usuario que registró el movimiento | → acceso.usuario (integración) |

## Módulo Inventario (esquema `inventario`)

| Tabla | Columna | Tipo | Descripción | Relaciones |
|---|---|---|---|---|
| categoria_articulo | id | int PK | Identificador de la categoría | ← articulo |
| categoria_articulo | nombre | varchar(100) UK | Nombre único | |
| categoria_articulo | descripcion | text | Descripción (opcional) | |
| categoria_articulo | tipo | varchar(20) | `PRODUCTO` o `INSUMO`; define el tipo de sus artículos | |
| categoria_articulo | categoria_padre_id | int FK nullable | Categoría base si es subcategoría de producto; nulo en bases e insumos | → categoria_articulo |
| categoria_articulo | activo | boolean | Baja lógica | |
| articulo | id | int PK | Identificador del artículo | ← producto, insumo, detalle_movimiento_inventario |
| articulo | codigo | varchar(30) UK | Código único | |
| articulo | nombre | varchar(150) | Nombre | |
| articulo | unidad | varchar(30) | Unidad de medida | |
| articulo | costo_unitario | numeric(18,2) | Costo de referencia, mayor o igual que 0 | |
| articulo | stock_minimo | numeric(18,3) | Umbral de bajo stock, mayor o igual que 0; por defecto 0 | |
| articulo | activo | boolean | Baja lógica | |
| articulo | categoria_id | int FK | Categoría del artículo | → categoria_articulo |
| producto | articulo_id | int PK, FK | Artículo de venta | → articulo (1:1) |
| producto | sku | varchar(30) UK | SKU generado automáticamente al registrar | |
| producto | precio_venta | numeric(18,2) | Precio de venta, mayor que 0 | |
| producto | descripcion | text | Descripción comercial del producto (opcional) | |
| producto | marca_id | int FK nullable | Marca opcional; si falta se omite del SKU | → marca_producto |
| producto | talla_id | int FK nullable | Obligatoria solo en productos de Ropa | → talla_producto |
| producto | color_id | int FK nullable | Obligatorio solo en productos de Ropa | → color_producto |
| producto | genero_id | int FK nullable | Obligatorio solo en productos de Ropa | → genero_producto |
| marca_producto | id | int PK | Identificador de la marca | ← producto |
| marca_producto | nombre | varchar(100) UK | Nombre único | |
| marca_producto | activo | boolean | Baja lógica | |
| talla_producto | id | int PK | Identificador de la talla | ← producto |
| talla_producto | nombre | varchar(30) UK | Nombre único | |
| talla_producto | activo | boolean | Baja lógica | |
| color_producto | id | int PK | Identificador del color | ← producto |
| color_producto | nombre | varchar(100) UK | Nombre único | |
| color_producto | activo | boolean | Baja lógica | |
| genero_producto | id | int PK | Identificador del género | ← producto |
| genero_producto | nombre | varchar(100) UK | Nombre único | |
| genero_producto | activo | boolean | Baja lógica | |
| producto_imagen | id | uuid PK | Identificador de la imagen | ← producto |
| producto_imagen | articulo_id | int FK | Producto dueño; índice único sobre activos (una imagen activa) | → producto |
| producto_imagen | clave | varchar(255) | Nombre de archivo generado (GUID + extensión), nunca nombre del usuario | |
| producto_imagen | nombre_original | varchar(255) | Nombre original del archivo subido | |
| producto_imagen | content_type | varchar(50) | `image/jpeg`, `image/png` o `image/webp` | |
| producto_imagen | tamano_bytes | bigint | Tamaño del binario procesado | |
| producto_imagen | ancho | int | Ancho en píxeles tras redimensionar | |
| producto_imagen | alto | int | Alto en píxeles tras redimensionar | |
| producto_imagen | hash_sha256 | varchar(64) | Hash del archivo almacenado | |
| producto_imagen | texto_alt | varchar(200) | Texto alternativo (opcional) | |
| producto_imagen | orden | int | Orden para ampliación futura a varias imágenes | |
| producto_imagen | activo | boolean | Baja lógica; al cambiar la foto se desactiva la anterior | |
| producto_imagen | creado_en | timestamptz | Fecha de registro | |
| insumo | articulo_id | int PK, FK | Artículo de personalización | → articulo (1:1) |
| insumo | descripcion | text | Descripción del insumo | ← detalle_orden_servicio (integración) |
| proveedor | id | int PK | Identificador del proveedor | ← movimiento_inventario |
| proveedor | razon_social | varchar(150) | Razón social | |
| proveedor | identificacion_fiscal | varchar(30) UK | Identificación fiscal (opcional, única) | ← telefono_proveedor |
| proveedor | correo | varchar(255) | Correo (opcional) | |
| proveedor | activo | boolean | Baja lógica; no se usa en compras nuevas | |
| telefono_proveedor | id | int PK | Identificador del teléfono | |
| telefono_proveedor | proveedor_id | int FK | Proveedor dueño del teléfono | → proveedor |
| telefono_proveedor | numero | varchar(30) | Número de contacto; único por proveedor | |
| telefono_proveedor | etiqueta | varchar(50) | Etiqueta opcional (Ventas, Compras, etc.) | |
| telefono_proveedor | es_principal | boolean | Teléfono principal del proveedor | |
| movimiento_inventario | id | uuid PK | Identificador del movimiento | ← detalle_movimiento_inventario, movimiento_cuenta_cliente |
| movimiento_inventario | tipo_movimiento | varchar(20) | `ENTRADA` o `SALIDA` | |
| movimiento_inventario | motivo | varchar(20) | `COMPRA`, `VENTA`, `CONSUMO`, `MERMA` o `AJUSTE` | |
| movimiento_inventario | ocurrido_en | timestamptz | Fecha del movimiento | |
| movimiento_inventario | referencia | varchar(100) | Número de factura o documento (opcional) | |
| movimiento_inventario | notas | text | Obligatorias en AJUSTE y MERMA | |
| movimiento_inventario | proveedor_id | int FK | Obligatorio solo en COMPRA | → proveedor |
| movimiento_inventario | cliente_id | uuid FK | Cliente de la venta (opcional) | → clientes.cliente (integración) |
| movimiento_inventario | orden_servicio_id | uuid FK | Obligatorio en CONSUMO; opcional en MERMA | → personalizacion.orden_servicio (integración) |
| movimiento_inventario | registrado_por_usuario_id | int FK | Usuario que registró el movimiento | → acceso.usuario (integración) |
| detalle_movimiento_inventario | id | int PK | Identificador de la línea | |
| detalle_movimiento_inventario | movimiento_id | uuid FK | Movimiento al que pertenece | → movimiento_inventario |
| detalle_movimiento_inventario | articulo_id | int FK | Artículo movido | → articulo |
| detalle_movimiento_inventario | cantidad | numeric(18,3) | Cantidad positiva | |
| detalle_movimiento_inventario | costo_unitario | numeric(18,2) | Costo de la operación (opcional, mayor o igual que 0) | |
| detalle_movimiento_inventario | precio_unitario | numeric(18,2) | Precio aplicado en venta (opcional, mayor o igual que 0) | |

Las compras generan referencias `FAC-00001`, `FAC-00002`, etc. con la secuencia `inventario.compra_proveedor_referencia_seq`.

Las categorías de producto son subcategorías de las bases fijas `Ropa`, `Accesorios` e `Higiene` (`categoria_padre_id`); las de insumo no tienen padre. El SKU de producto se genera en el servidor como `XXX-0001[-MAR][-TALLA]` (3 letras de la subcategoría, secuencia de 4 dígitos por prefijo, marca opcional y talla solo en Ropa) y no cambia al editar el artículo. El stock nunca se persiste: se calcula desde `detalle_movimiento_inventario`.
Las imágenes de producto siguen la Fase 1 de `docs/ai/analisis-registro-imagenes.md`: los binarios viven en `ImageStorage:RootPath` (por defecto `<ContentRootPath>/image-storage`, fuera de `wwwroot` e ignorado por git), no en PostgreSQL; la tabla `producto_imagen` guarda solo metadatos y se sirven por `GET /inventario/imagenes/{articuloId:int}`. Al subir se validan los magic bytes (JPG/PNG/WebP) y se decodifica, redimensiona a máx. 1600 px y recodifica con SkiaSharp (MIT), generando una clave con GUID; cambiar o eliminar desactiva la fila anterior y borra el archivo del disco.

## Módulo Personalizacion (esquema `personalizacion`)

| Tabla | Columna | Tipo | Descripción | Relaciones |
|---|---|---|---|---|
| tecnica_personalizacion | id | int PK | Identificador de la técnica | ← linea_orden_tecnica |
| tecnica_personalizacion | nombre | varchar(100) UK | Nombre único (sublimación, DTF, etc.) | |
| tecnica_personalizacion | descripcion | text | Descripción (opcional) | |
| tecnica_personalizacion | activo | boolean | Baja lógica | |
| orden_servicio | id | uuid PK | Identificador de la orden | ← detalle_orden_servicio, movimiento_inventario, movimiento_cuenta_cliente |
| orden_servicio | numero_orden | varchar(20) UK | Número autoincremental `OS-000001` (secuencia `orden_servicio_numero_seq`) | |
| orden_servicio | estado | varchar(20) | `PENDIENTE`, `EN_PROCESO`, `LISTO`, `ENTREGADO` o `CANCELADO` | |
| orden_servicio | solicitado_en | timestamptz | Fecha de solicitud | |
| orden_servicio | vence_en | timestamptz | Fecha de entrega; mayor o igual que `solicitado_en` | |
| orden_servicio | total_cotizado | numeric(18,2) | Valor del servicio presupuestado, mayor o igual que 0 | |
| orden_servicio | total_final | numeric(18,2) | Valor final al cerrar la orden (opcional) | |
| orden_servicio | notas | text | Observaciones | |
| orden_servicio | cliente_id | uuid FK | Cliente de la orden | → clientes.cliente (integración) |
| orden_servicio | creado_por_usuario_id | int FK | Usuario que creó la orden | → acceso.usuario (integración) |
| detalle_orden_servicio | id | int PK | Identificador de la línea | ← linea_orden_tecnica |
| detalle_orden_servicio | orden_servicio_id | uuid FK | Orden a la que pertenece | → orden_servicio |
| detalle_orden_servicio | insumo_id | int FK | Insumo previsto para el consumo de materiales (opcional) | → inventario.insumo (integración) |
| detalle_orden_servicio | articulo | varchar(150) | Artículo o categoría sobre la que se trabaja; opcional solo para datos históricos | |
| detalle_orden_servicio | es_aportado_por_cliente | boolean | Indica si el cliente aportó el artículo; puede ser nulo en datos históricos | |
| detalle_orden_servicio | descripcion | varchar(200) | Trabajo solicitado para la línea | |
| detalle_orden_servicio | cantidad | numeric(18,3) | Cantidad positiva | |
| detalle_orden_servicio | precio_unitario | numeric(18,2) | Precio unitario, mayor o igual que 0 | |
| detalle_orden_servicio | notas | text | Notas adicionales de la prenda o del trabajo | |
| linea_orden_tecnica | detalle_orden_servicio_id | int PK, FK | Línea de la orden | → detalle_orden_servicio |
| linea_orden_tecnica | tecnica_id | int PK, FK | Técnica aplicada | → tecnica_personalizacion |

## Módulo Notificaciones (esquema `notificaciones`)

| Tabla | Columna | Tipo | Descripción | Relaciones |
|---|---|---|---|---|
| notificacion | id | uuid PK | Identificador de la notificación | |
| notificacion | titulo | varchar(150) | Título | |
| notificacion | mensaje | text | Contenido | |
| notificacion | canal | varchar(20) | `WHATSAPP`, `SMS` o `CORREO` | |
| notificacion | estado | varchar(20) | `PENDIENTE`, `ENVIADA`, `LEIDA` o `FALLIDA` | |
| notificacion | creado_en | timestamptz | Fecha de creación | |
| notificacion | enviado_en | timestamptz | Fecha de envío (opcional) | |
| notificacion | leido_en | timestamptz | Fecha de lectura (opcional) | |
| notificacion | usuario_id | int FK | Destinatario interno; exclusivo con cliente_id | → acceso.usuario (integración) |
| notificacion | cliente_id | uuid FK | Destinatario cliente; exclusivo con usuario_id | → clientes.cliente (integración) |

## Relaciones entre esquemas (migración de integración)

| Tabla origen | Columna | Tabla destino |
|---|---|---|
| inventario.movimiento_inventario | cliente_id | clientes.cliente |
| inventario.movimiento_inventario | orden_servicio_id | personalizacion.orden_servicio |
| inventario.movimiento_inventario | registrado_por_usuario_id | acceso.usuario |
| personalizacion.orden_servicio | cliente_id | clientes.cliente |
| personalizacion.orden_servicio | creado_por_usuario_id | acceso.usuario |
| personalizacion.detalle_orden_servicio | insumo_id | inventario.insumo |
| clientes.movimiento_cuenta_cliente | orden_servicio_id | personalizacion.orden_servicio |
| clientes.movimiento_cuenta_cliente | movimiento_inventario_id | inventario.movimiento_inventario |
| clientes.movimiento_cuenta_cliente | registrado_por_usuario_id | acceso.usuario |
| clientes.movimiento_fidelidad_cliente | registrado_por_usuario_id | acceso.usuario |
| notificaciones.notificacion | usuario_id | acceso.usuario |
| notificaciones.notificacion | cliente_id | clientes.cliente |

Todas usan `ON DELETE RESTRICT`.

La migración que elimina `asignado_a_usuario_id` debe aplicarse en dos pasos: primero `IntegracionDbContext` retira la FK y luego `PersonalizacionDbContext` elimina la columna. Para bases nuevas, aplica primero la migración inicial de Personalización, después Integración y finalmente las migraciones pendientes de Personalización.

`DatabaseMigrator` (`Infrastructure/Persistence/DatabaseMigrator.cs`) centraliza ese orden: Acceso → Inventario → Personalización hasta `20261109043421_InitialCreate` → Clientes → Notificaciones → Integración → Personalización pendiente. Expone `GetPendingMigrationsAsync` y `MigrateAsync`; lo usan el host de escritorio y las pruebas de integración.

## Despliegue de escritorio

- `src/SistemaDDJ.Desktop` es un `WinExe` (`net10.0-windows`, `AssemblyName=SistemaDDJ`) que referencia a `SistemaDDJ.Web` y usa WinForms + WebView2.
- Al iniciar resuelve la carpeta de datos (`--data-dir`, `DDJ_DATA_DIR` o `%LOCALAPPDATA%\SistemaDDJ\data`), crea `pgdata`, `images`, `config`, `backups`, `logs` y `webview2`, y lee/crea `config\desktop.json` (puerto local y contraseña aleatoria).
- Si no existe `DDJ_EXTERNAL_CONNECTION`, inicializa PostgreSQL portable (`pgsql\bin\initdb.exe`), lo arranca en `127.0.0.1` con `pg_ctl` y crea la base `web_ddj`; si existe `DDJ_PGSQL_BIN`, usa esa carpeta de binarios (desarrollo).
- Antes de aplicar migraciones pendientes sobre una base existente ejecuta `pg_dump -Fc` en `backups\pre-migration-*.dump` (conserva 5).
- Levanta la app web en `http://127.0.0.1:0` (puerto libre), entorno `Production`, sin redirección HTTPS y con `ImageStorage:RootPath` apuntando a `images`.
- La ventana WinForms aloja WebView2 con carpeta de usuario propia; al cerrar detiene el host web y PostgreSQL (`pg_ctl -m fast stop`). Un mutex `Local\SistemaDDJ.Desktop` impide doble instancia.
- `deploy\publish.ps1` publica autónomo `win-x64`, copia `pgsql` y el instalador offline de WebView2, y compila `deploy\installer\SistemaDDJ.iss` con Inno Setup (instalación por usuario en `%LOCALAPPDATA%\Programs\SistemaDDJ`, datos fuera de la carpeta de programa).
