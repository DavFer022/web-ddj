---
descripcion: Archivo para fix rapidos como elementos visuales, correcciones ligeras y otros bugs que surgan durante las pruebas manuales del sistema.
regla: Priorizar el arreglo rapido sin tanto protocolo. En caso de ser algo que impacte demasiado notificarlo para darle un tratamiento mas serio
---

- El catalogo de inventario donde esta `Nueva categoría` y `Nuevo artículo` ponlo en otra pestaña como `Proveedores` por ejemplo, con un boton sticky en la esquina de la vista `Inventario` que lleve a esa vista. Dejemos la vista `Inventario` unicamente para ver un resumen y el catalogo.
- vista `Proveedores` que el listado se vea en bloque debajo de la Card de agregar un nuevo proveedor y distribuir el contenido de esa card para ocupar la fila.
- vista `Compra a proveedor`, mostrar listas de compras realizadas.

- Generales: campos Seleccione proveedor, Articulo, Cliente, Producto, que son dropdown hacerlos capaces de escribir y que traigan los resultados

#### Correcciones manuales recientes

- [x] Los autocompletados de Inventario permiten reabrir las opciones después de seleccionar.
- [x] Las referencias de precio de Inventario se muestran en USD.
- [x] Las compras se pueden imprimir o guardar como PDF y reciben una referencia FAC autoincremental.
- [x] Al limpiar el artículo de una línea de compra también se limpian cantidad y costo.
- [x] El catálogo permite ver, editar, desactivar y reactivar categorías desde un modal.
