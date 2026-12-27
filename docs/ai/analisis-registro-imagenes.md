---
titulo: Análisis de registro de imágenes
descripcion: Opciones para guardar imágenes sin sobrecargar la base de datos, con recomendación local y de producción.
---

# Análisis de registro de imágenes

## Objetivo

Permitir adjuntar imágenes (por ejemplo, de productos) sin degradar PostgreSQL ni complicar el despliegue actual: monolito Blazor/ASP.NET Core, un solo proceso y persistencia EF Core por módulo.

## Opciones evaluadas

| Opción | Ventajas | Costos / riesgos |
|---|---|---|
| **Binario en PostgreSQL (`bytea`)** | Transacción única con el registro; respaldo en un solo lugar; sin rutas de archivos. | La BBDD crece con cada imagen: backups más grandes y lentos, más memoria al leer entidades si no se excluye la columna, y consultas/reportes más pesados. Solo defendible para miniaturas o pocas imágenes pequeñas. |
| **Archivos en el servidor + metadatos en BBDD** | BBDD liviana; servir archivos es barato; backup del volumen separado; sin dependencia nueva. | Hay que respaldar archivos y BBDD juntos; permisos/rutas por ambiente; con varias instancias haría falta almacenamiento compartido. |
| **Object storage S3-compatible (S3, MinIO en el mismo hosting)** | Escala a varias instancias; URLs firmadas; ciclo de vida y CDN fáciles; la BBDD guarda solo la clave. | Infraestructura y credenciales extra; en local hay que levantar MinIO o simularlo. |
| **Servicio externo de imágenes** | Resize/CDN listos sin operar nada. | Dependencia de proveedor, costo por uso, datos fuera del sistema y lock-in. |

## Recomendación

**Fase 1 (local y producción de un solo servidor): archivos fuera de `wwwroot` + metadatos en PostgreSQL.**

- Tabla propia del módulo dueño (Integridad referencial simple), por ejemplo `producto_imagen`: `id uuid`, `producto_id` (FK al artículo), `clave` (ruta relativa / nombre generado, nunca el nombre del usuario), `nombre_original`, `content_type`, `tamano_bytes`, `ancho`, `alto`, `hash_sha256`, `texto_alt`, `orden`, `activo`, `creado_en`.
- Binarios en una raíz configurada (`ImageStorage:RootPath`), fuera de `wwwroot`: en desarrollo una carpeta local ignorada por git; en producción un volumen persistente respaldado junto con la BBDD.
- La app sirve las imágenes por un endpoint propio (con autorización cuando exista autenticación), valida tipo real por magic bytes y tamaño máximo, y genera la clave con GUID + hash. Nunca confiar en la extensión enviada.
- Redimensionar al subir (máx. ~1600 px) antes de guardar: una foto de celular de varios MB baja a unos cientos de KB y eso, más que el contenedor, es lo que evita sobrecargar disco y red. Requiere una librería de imágenes (decisión aparte).

**Fase 2 (si hay varias instancias o CDN): cambiar solo el proveedor de almacenamiento** a S3/MinIO guardando la misma `clave` en BBDD. La tabla y el código de negocio no cambian.

## Qué evitar

- Guardar `bytea` en tablas de negocio calientes (artículos, movimientos): castiga backups y lecturas de todo el módulo Inventario.
- Guardar archivos bajo `wwwroot` con nombre elegido por el usuario: se borran en cada deploy y abren riesgos de path traversal / ejecución de contenido.
- URL pública sin endpoint propio cuando las imágenes puedan requerir permisos.

## Conclusión

Archivos en disco/volumen + metadatos en PostgreSQL ahora; S3-compatible después si el despliegue escala. Sin implementación en esta tarea: queda como decisión para cuando se construya el registro de imágenes.
