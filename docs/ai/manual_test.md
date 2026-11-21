---
descripcion: Archivo para fix rapidos como elementos visuales, correcciones ligeras y otros bugs que surgan durante las pruebas manuales del sistema.
regla: Priorizar el arreglo rapido sin tanto protocolo. En caso de ser algo que impacte demasiado notificarlo para darle un tratamiento mas serio
---

**importante** Hice un cambio en la estrucutura de la bbdd, ahora articulo no tiene columna `tipo`, ahora lo hereda desde la tabla `categoria_articulo` que tiene una columna tipo, actualiza el MER, actualiza el back y agrega ese campo seleccionable en la vista de creacion de categoria

- En /inventario/catalogo quiero que el campo Categoria filtre segun el tipo, si se eligue Producto venta trae ropa etc, si es Insumo trae los insumos
- Mejora los imputs asi: Label siempre visible como en los Select; Mostrar formato del campo como placeholder para indicar que se pide
