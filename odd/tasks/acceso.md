# Acceso: autenticación, autorización y gestión de usuarios

Rama: `feature/acceso` (desde `develop`). Entrega: commits de unidad de trabajo sin push (confirmación del usuario requerida). Runner: `dotnet build SistemaDDJ.sln`, `dotnet test SistemaDDJ.sln` con `DDJ_TEST_CONNECTION`.

## Specs

### S1 (HU-01: Inicio y cierre de sesión)

**Como** Usuario del sistema de la tienda **Quiero** iniciar y cerrar sesión con mi usuario/correo y contraseña **Para** acceder a los módulos del sistema.

- Permite iniciar sesión con credenciales válidas de un `USUARIO` activo (`activo = true`).
- Rechaza el acceso con credenciales inválidas o si el usuario está inactivo (`activo = false`), mostrando un mensaje claro sin exponer detalles sensibles.
- Al cerrar sesión, invalida la sesión actual y redirige a `/login`.
- Las rutas protegidas redirigen a `/login` cuando el usuario no está autenticado.

### S2 (HU-02: Autorización por roles (Admin vs Usuarios))

**Como** admin del sitema de la tienda **Quiero** restringir operaciones críticas según el rol asignado al usuario **Para** evitar que usuarios sin permisos modifiquen configuraciones, usuarios o ajustes sensibles

- Un usuario puede tener uno o más roles mediante `USUARIO_ROL`.
- El usuario `Trabajador` pueden operar ventas, órdenes de servicio, consumos de insumos, cobros, catálogo de beneficios de fidelidad, ajustes manuales de inventario, gestionar clientes
- Solo el rol `Admin` puede gestionar usuarios/roles, ademas de ver todo el sistema.
- La restricción se valida tanto en la interfaz como en la lógica del servidor.

### S3 (HU-03: Gestión de usuarios y baja lógica sin pérdida de trazabilidad)

**Como** admin del sitema de la tienda **Quiero** crear usuarios, asignarles roles y desactivarlos a voluntad **Para** revocar su acceso sin perder el historial de ventas, movimientos u órdenes que registraron

- No permite registrar dos usuarios con el mismo `correo`.
- Desactivar un usuario (`activo = false`) conserva intactos sus registros históricos en `MOVIMIENTO_INVENTARIO`, `ORDEN_SERVICIO`, `MOVIMIENTO_CUENTA_CLIENTE` y `MOVIMIENTO_FIDELIDAD_CLIENTE`.
- No permite desactivar ni quitar el rol `Admin`.

## Tasks

- T1 (S1-S3): Adaptar `AccesoDbContext` a ASP.NET Core Identity (`IdentityUser<int>`/`IdentityRole<int>`), migración aditiva `20261231032741_IdentidadSobreAcceso` y registro de servicios — inline, completada.
- T2 (S1): Inicio/cierre de sesión vía endpoints HTTP con antiforgery, rutas protegidas y primer Admin en Production — inline, completada.
- T3 (S2-S3): Policies `Admin`/`Operador`, menú condicional y gestión de usuarios con baja lógica — inline, completada.
- T4 (S1-S3): Pruebas RED/GREEN, adaptación de smoke y Playwright, y documentación — inline, completada con salvedad de flakiness preexistente en browser tests.

## Log

L1 (2026-12-30): "hay que implementar las HU que tienen que ver con el acceso y las autorizaciones. Para esta parte usa librerias nativas, no crees un sistema desde cero si ya existe (ASP.NET Core Identity) igual haz una evaluacion y presentame las propuestas"
L2 (2026-12-30): Tras evaluar tres propuestas (A: Identity adaptado a `acceso`, B: tablas paralelas, C: cookies + `PasswordHasher`), el usuario eligió **Propuesta A**.
Decisión: se usa `IdentityUser<int>`/`IdentityRole<int>` sobre el esquema `acceso` existente conservando `usuario.id` y las FK cruzadas; la interpretación operativa de "No permite desactivar ni quitar el rol `Admin`" es proteger al último `Admin` activo para no dejar el sistema sin administración.
Evidencia RED: `AccesoHttpTests` (4 rutas protegidas devolvían 200/404 en vez de redirect a `/login`).
Evidencia GREEN: `dotnet build SistemaDDJ.sln` 0 errores; 191/191 tests no-browser (incluidos 40/40 de `Acceso` + `AppSmokeTests`); migración aplicada en `web_ddj`.
Correcciones posteriores a la primera validación:
- `/acceso/login` recibe `recordarme` como `string?` y acepta `on`/`true`/`1` (`MudCheckBox` envía `on`); test de regresión agregado.
- `DevelopmentDataSeeder` asigna contraseñas de desarrollo a cuentas preexistentes sin `password_hash` conservando `id`/historial (verificado en `web_ddj`). `ConfigurarPrimerAdmin` se habilita mientras ningún usuario activo tenga contraseña y recupera por correo la cuenta existente sin perder `id`/historial; test de regresión agregado.
- Estabilización de Playwright: `AppHostBrowser.IrAAsync` espera el WebSocket `/_blazor?id=` antes de interactuar; se agregó login a todas las clases (incluida `ImagenesBrowserTests`) y se movió `LimpiarAsync` antes del arranque del host en `QrPrintBrowserTests` para no revocar la cookie del usuario de navegador.
- **Verificación final:** `dotnet build SistemaDDJ.sln` 0 errores y `dotnet test SistemaDDJ.sln` **217/217** (7m56s), sin hosts huérfanos.
- Ojo de visibilidad de contraseña agregado con `OnAdornmentClick` en los 4 campos de `ConfigurarPrimerAdmin.razor` y `Usuarios.razor` (24/24 en `Acceso` + test de navegador `Usuarios_OjoDeContrasena_MuestraYOculta`). `/login` quedó sin ojo a pedido del usuario: su `<form method="post">` nativo no despacha eventos Blazor y se resolverá en otra iteración.
- Primer arranque en el cliente: `Login.razor` redirige a `/acceso/configurar` si ningún usuario activo tiene `password_hash`, cerrando el hueco de la instalación nueva sin barra de direcciones en WebView2.
Ajuste técnico: en Blazor Interactive Server `SignInManager` no dispone de `HttpContext` durante eventos del circuito; login y logout se exponen como endpoints HTTP (`/acceso/login`, `/acceso/logout`) con `<AntiforgeryToken />`, y `OnValidatePrincipal` rechaza cookies de usuarios inactivos en la siguiente petición.
Dependencias: `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore`, `Relational`, `Design` y `Microsoft.AspNetCore.Mvc.Testing` actualizados a 10.0.16 para corregir CVE-2026-133289 (alta) y GHSA-47j5-f64q-w7xc.
