---
descripcion: Archivo para fix rapidos como elementos visuales, correcciones ligeras y otros bugs que surgan durante las pruebas manuales del sistema.
regla: Priorizar el arreglo rapido sin tanto protocolo. En caso de ser algo que impacte demasiado notificarlo para darle un tratamiento mas serio
---

#### General

- Los munues select tienen un bug, cuando seleccionas un contenido se desactiva la flecha y no permite seleccionar otro, hay que borrar el contenido y volver a seleccionar
- Las referencias de precios debe ser en dolares

#### Compra a proveedor:

- Una opcion para ver exportar la orden de compra realizada en formato PDF. (si hay que instalar librerias me dices)
- Que la referencia se llene automaticamente con un formato autoincremental (FAC-00001)
- Con el problema de los select, si quitas un articulo que elegiste en Lineas de compra, los datos de ese articulo queden en los otros campos hasta que eliges otro, deberian quitarse cuando quitas la seleccion

#### Orden de servicio:

- [x] Eliminar la columna Asignado_a en la bbdd
- [x] Adaptar el formato de la orden a `docs/ai/Diagrams/Orden de servicio-1` y `Orden de servicio-2`
  - [x] Imprimir o guardar como PDF la orden de servicio con sus datos.
  - [x] Guardar el artículo/categoría trabajado en cada línea de detalle, no en una sección aparte.
  - [x] Usar la descripción para el trabajo solicitado y conservar notas adicionales.

#### Catalogo inventario:

- En categotia, un boton que diga "Ver categorias" y abra un menu modal con todas las categorias registradas para eliminar una o editarla
