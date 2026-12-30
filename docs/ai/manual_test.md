---
descripcion: Archivo para fix rapidos como elementos visuales, correcciones ligeras y otros bugs que surgan durante las pruebas manuales del sistema.
regla: Priorizar el arreglo rapido sin tanto protocolo. En caso de ser algo que impacte demasiado notificarlo para darle un tratamiento mas serio
---

# Generales

- Los chips de notificaciones (registro exitoso, fallido etc) quedan en la parte de arriba y si estamos en el fondo de la pagina no se ven. Tienen que ser flotantes de manera que se vean siempre sin importar en donde este (como los Alerts pero sin bloquear nada)
- Inputs html deben corresponder con el tipo que van a recibir (txt es txt, correo es email, enteros con enteros etc) revisar cuales para filtrar y validar datos desde el front

# Modulo Configuracion

- poner una barra de busqueda en todos las pestañas para filtrar rapido

# Modulo Cliente

- Cambiar Ver ficha -> Ficha
- El registro de movimientos de puntos ponerlo en una pestaña a parte
- Variacion de puntos aceptar solo numeros desde el front
  - El input Cliente debe dejar poner texto y buscar, como lo hace Categoria Base y similares.
- Cuando se registra el pago inicial, en la columna Notas de la ficha de el cliente sale el uuid de la orden, deberia salir la referencia de la orden
- En ver Ficha, en la seccion Compras que se pueda ver los productos que se le vendieron al cliente (en un modal a parte, como la Lista de Categorias)

# Modulo Personalizacion

- En una nueva orden, en lineas de la orden, el input Tecnicas muestra el nr de ide, deberia mostrar el nombre de las tecnicas seleccionadas
  - Input Insumos previsto, mostrar solo el nombre del insumo, no el codigo

# Modulo inventario

- El dashboard no registra bien los insumos, dice que hay 3 y tenemos 5 registrados
- En Ventas, que haya la opcion de registrar a un nuevo cliente (sin salir desde esa pagina, con un modal)
