---
descripcion: Archivo para fix rapidos como elementos visuales, correcciones ligeras y otros bugs que surgan durante las pruebas manuales del sistema.
regla: Priorizar el arreglo rapido sin tanto protocolo. En caso de ser algo que impacte demasiado notificarlo para darle un tratamiento mas serio
---

Esta tarea es larga, no lo hagas de una sola vez, separala en cada odd cuando corresponda.

## Agregar registro de imagenes (analisis, no implementacion)

Como hacerlo sin sobrecargar la BBDD, opciones locales y cual se puede llevar a produccion

## Inventario/Compras

- No registra las compras
- Filtrar Articulo por tipo producto
- Editar un articulo guardado

# Cambios que hay que hacer

- Agregar subcategoria usando la misma tabla de categorias (autoreferencial), necesito una columna Base que representa las categorias principales (Ropa, Accesorios, Higiene) y las otras categorias seran hijas de este.
- En la card de Nueva categoria se deben registrar solo Subcategorias, las categorias Base ya estaran registradas y no se agregan nuevas

**Estos cambios son para tipo Producto, los insumos se siguen manejando como hasta ahora.**

- Agregar tablas de complemento de producto: Marca, Talla, Color, Genero
- Condicionar los campos que se muestran a la hora de registrar un Articulo tipo Producto: Ropa [(sub)Categoria, Codigo, SKU, Descripcion, Talla, Color, Genero, Unidad, Costo, Stock, Precio de venta], Accesorio [(sub)Categoria, Codigo, SKU, Descripcion, Unidad, Costo, Stock, Precio de venta], Higiene [(sub)Categoria, Codigo, SKU, Descripcion, Unidad, Costo, Stock, Precio de venta]. Que primero salgan los campos Tipo y Categoria (Base), cuando se seleccione uno se desplieguen los demas campos segun la Categoria seleccionada.

- Articulo: Adaptarlo al modelo de la hoja de calculo
  Crear el SKU auto, Todo en mayusculas, usar 3 primeras letras de (sub)Categoria, secuencia 0001, 3 primeras letras de la marca y si es Ropa la Talla. ej Ropa: BRA-00010-JOR-M ; ej Accesorio: COR-0004-SHE
