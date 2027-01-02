# Sistema DD&J

Aplicación web para la gestión de una tienda de ropa y personalización, construida con Blazor, ASP.NET Core, EF Core, PostgreSQL y MudBlazor.

## Requisitos

- .NET SDK 10
- PostgreSQL disponible localmente

## Configuración local

La aplicación lee la cadena de conexión `ConnectionStrings:DefaultConnection` desde .NET User Secrets. No guardes credenciales en `appsettings.json` ni en Git.

Para configurar una conexión en tu equipo:

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=web_ddj;Username=postgres;Password=<tu-contraseña>" --project src/SistemaDDJ.Web
```

Las imágenes de producto se guardan como archivos fuera de `wwwroot`, en `<ContentRootPath>/image-storage` por defecto. Para usar otro volumen persistente, configura `ImageStorage:RootPath` (variable de entorno `ImageStorage__RootPath` o User Secrets); el directorio debe existir o poder crearse y respaldarse junto con la base de datos.

Ejecuta la aplicación:

```sh
dotnet run --project src/SistemaDDJ.Web
```

## Acceso y autorización

La aplicación usa ASP.NET Core Identity (`IdentityUser<int>`/`IdentityRole<int>`) sobre el esquema `acceso`, conservando `usuario.id` y todas las claves foráneas históricas. El inicio y cierre de sesión son endpoints HTTP (`/acceso/login`, `/acceso/logout`) con token antiforgery; las rutas de negocio requieren autenticación y el rol `Admin` o `Trabajador` según la política.

- En `Development`, el seeder crea `admin@ddj.local` / `Admin123!` (rol `Admin`), `trabajador@ddj.local` / `Trabajador123!` (rol `Trabajador`) y `inactivo@ddj.local` / `Trabajador123!` (inactivo). Si la base de desarrollo ya tenía esos usuarios de antes de Identity, el seeder les asigna la contraseña de desarrollo conservando su `id` e historial. Son credenciales de desarrollo, no se usan en producción.
- En `Production` (incluido el instalador de escritorio), cuando ningún usuario activo tiene contraseña se muestra `/acceso/configurar` para crear la primera cuenta `Admin` con la contraseña elegida; después se redirige a `/login`. Si se indica un correo que ya existía en una base migrada, se recupera esa cuenta conservando su `id` e historial.
- Un `Admin` puede crear usuarios, asignar roles, restablecer contraseñas y desactivar/reactivar cuentas en `/acceso/usuarios`. La baja es lógica (`activo = false`), revoca la sesión en la siguiente petición y conserva todo el historial. El último `Admin` activo no puede desactivarse ni perder su rol.
- Si se migra una base existente a esta versión, los usuarios previos conservan su `id` y su historial, pero no tienen contraseña hasta que se les asigne una en `/acceso/configurar` (Production) o automáticamente para las cuentas de desarrollo conocidas (Development); una vez dentro, cualquier Admin puede restablecer contraseñas desde `/acceso/usuarios`.

## Pruebas

Ejecuta la suite con:

```sh
dotnet test SistemaDDJ.sln
```

Las pruebas están en `tests/SistemaDDJ.Tests`. Las pruebas de integración que requieren PostgreSQL usan la variable de entorno `DDJ_TEST_CONNECTION` con una base que termine en `_tests` (por ejemplo `web_ddj_tests`). La base se crea si no existe; nunca se usa la base de desarrollo. Configura la variable y ejecuta las pruebas en la misma terminal.

PowerShell:

```powershell
$env:DDJ_TEST_CONNECTION = "Host=127.0.0.1;Port=5433;Database=web_ddj_tests;Username=postgres;Password=<tu-contraseña>"
dotnet test SistemaDDJ.sln
```

Bash:

```sh
export DDJ_TEST_CONNECTION='Host=127.0.0.1;Port=5433;Database=web_ddj_tests;Username=postgres;Password=<tu-contraseña>'
dotnet test SistemaDDJ.sln
```

### Pruebas de navegador (Playwright)

Las pruebas de navegador usan `Microsoft.Playwright.Xunit`: levantan la aplicación real en un puerto libre con la base de pruebas y verifican interacción (modal QR, vista previa de impresión, selección de días y creación de órdenes desde el calendario). Instala Chromium una sola vez:

```sh
dotnet run --project tools/PlaywrightBrowserInstaller -- install chromium
```

El instalador usa la misma versión de Playwright que el proyecto de pruebas. Si la política de ejecución de PowerShell lo permite, también puedes usar `pwsh tests/SistemaDDJ.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`.

Ejecuta solo las pruebas de navegador (requieren `DDJ_TEST_CONNECTION` como el resto de integración y, preferiblemente, la aplicación detenida para evitar bloqueos del ejecutable):

```sh
dotnet test tests/SistemaDDJ.Tests/SistemaDDJ.Tests.csproj --filter 'FullyQualifiedName~BrowserTests'
```

Si la aplicación de desarrollo está abierta y bloquea los binarios, usa un directorio de salida aparte: `dotnet build SistemaDDJ.sln --artifacts-path <ruta>` y `dotnet test ... --artifacts-path <ruta> --no-build`.

En Linux, si faltan dependencias del sistema para Chromium, ejecuta `dotnet run --project tools/PlaywrightBrowserInstaller -- install --with-deps chromium`.

## Base de datos

El proyecto usa EF Core con Npgsql. Cada módulo tiene su propio `DbContext` y su esquema PostgreSQL (`acceso`, `inventario`, `personalizacion`, `clientes`, `notificaciones`). Las claves foráneas entre esquemas se crean en un contexto de integración que normalmente se aplica al final, respetando las dependencias de las migraciones.

Aplicar migraciones desde cero, en este orden:

```sh
dotnet tool restore
dotnet ef database update --context AccesoDbContext --project src/SistemaDDJ.Web
dotnet ef database update --context InventarioDbContext --project src/SistemaDDJ.Web
dotnet ef database update 20261109043421_InitialCreate --context PersonalizacionDbContext --project src/SistemaDDJ.Web
dotnet ef database update --context ClientesDbContext --project src/SistemaDDJ.Web
dotnet ef database update --context NotificacionesDbContext --project src/SistemaDDJ.Web
dotnet ef database update --context IntegracionDbContext --project src/SistemaDDJ.Web
dotnet ef database update --context PersonalizacionDbContext --project src/SistemaDDJ.Web
```

La última migración de `PersonalizacionDbContext` elimina una columna que tenía una FK administrada por `IntegracionDbContext`. Por eso, en una base existente aplica primero `IntegracionDbContext` y después `PersonalizacionDbContext`; en una base nueva, deja `PersonalizacionDbContext` en `InitialCreate` hasta que se haya aplicado Integración.

Al ejecutar la aplicación en Development se cargan datos de prueba (solo si la base no tiene usuarios y no hay migraciones pendientes en ningún contexto).

Nueva migración de un módulo:

```sh
dotnet ef migrations add <Nombre> --context InventarioDbContext --project src/SistemaDDJ.Web --output-dir Modules/Inventario/Data/Migrations
```

Nueva migración de integración (claves entre esquemas):

```sh
dotnet ef migrations add <Nombre> --context IntegracionDbContext --project src/SistemaDDJ.Web --output-dir Infrastructure/Persistence/Integracion/Migrations
```

## Despliegue en PC del cliente (Windows)

La aplicación se entrega como un instalador offline para Windows x64: instala `Sistema DD&J` en `%LOCALAPPDATA%\Programs\SistemaDDJ`, crea un acceso directo en el escritorio y abre la aplicación en una ventana de escritorio (WebView2). La PC del cliente no necesita .NET, PostgreSQL ni internet: el ejecutable es autónomo y lleva PostgreSQL 18 portable incluido.

### 1. Preparar el entorno de compilación (una sola vez, con internet)

Requisitos en la máquina que compila: .NET SDK 10, PowerShell y `winget` (para instalar Inno Setup si falta).

```powershell
powershell -ExecutionPolicy Bypass -File deploy\prepare.ps1
```

Descarga en `.deploy\cache` (ignorado por git) PostgreSQL 18.1 portable y el instalador offline de WebView2, y verifica o instala Inno Setup 6.

### 2. Generar el instalador

```powershell
powershell -ExecutionPolicy Bypass -File deploy\publish.ps1
```

- Publica `src\SistemaDDJ.Desktop` autónomo (`win-x64`) en `artifacts\publish\SistemaDDJ`.
- Copia PostgreSQL portable y el instalador de WebView2.
- Genera `artifacts\installer\SistemaDDJ-Setup-<versión>.exe` (la versión sale de `<Version>` en `src\SistemaDDJ.Desktop\SistemaDDJ.Desktop.csproj`).

No se requiere ninguna clave ni licencia externa: todas las dependencias, incluido SkiaSharp (MIT) para imágenes, compilan en `Release` sin registro previo. Para publicar una versión nueva, cambia `<Version>` en ese `.csproj` y vuelve a ejecutar `publish.ps1`.

### 3. Instalar en la PC del cliente (sin internet)

1. Copia `SistemaDDJ-Setup-<versión>.exe` en un pendrive o por red local.
2. Doble clic en el instalador (no requiere permisos de administrador; instala para el usuario actual).
3. Al finalizar se abre `Sistema DD&J`; en adelante se inicia con el icono del escritorio.
4. La primera vez tarda unos segundos más porque inicializa PostgreSQL y aplica las migraciones; después abre directo.

El instalador solo instala WebView2 si la PC no lo tiene (Windows 11 y Windows 10 actualizados ya lo incluyen).

### Datos, actualizaciones y respaldos

- Los datos del cliente viven fuera de la carpeta del programa, en `%LOCALAPPDATA%\SistemaDDJ\data`: `pgdata\` (PostgreSQL), `images\` (imágenes de producto), `config\desktop.json` (puerto local y contraseña generada), `backups\` y `logs\`.
- **Actualizar**: ejecuta el instalador nuevo encima del anterior (no desinstales primero). Reemplaza solo el programa; la base, las imágenes y la configuración no se tocan. Al abrir, la app detecta migraciones pendientes, hace un respaldo automático con `pg_dump` en `backups\pre-migration-*.dump` (conserva los últimos 5) y aplica las migraciones en orden antes de mostrar la interfaz.
- Si se desinstala, los datos de `%LOCALAPPDATA%\SistemaDDJ\data` se conservan.
- Todas las versiones usan PostgreSQL 18; no cambies la versión mayor sin migrar los datos.
- Logs: `%LOCALAPPDATA%\SistemaDDJ\data\logs\desktop.log` y `postgres.log`.
- La aplicación web solo escucha en `127.0.0.1` (HTTP local) y PostgreSQL en `127.0.0.1` en un puerto local elegido al primer arranque (por defecto 55432).
- Si la app ya está abierta, volver a abrir el icono avisa que ya está abierta y no crea otra instancia.

### Probar la publicación sin instalar

```powershell
artifacts\publish\SistemaDDJ\SistemaDDJ.exe --smoke-test --data-dir "$env:TEMP\ddj-smoke"
```

Levanta PostgreSQL embebido, aplica migraciones, verifica la página principal y los recursos estáticos, detiene todo y devuelve código 0 si funcionó. Para desarrollo se pueden usar `DDJ_EXTERNAL_CONNECTION` (cadena a una base existente), `DDJ_PGSQL_BIN` (carpeta `bin` de PostgreSQL) y `--data-dir` o `DDJ_DATA_DIR` (carpeta de datos alternativa).

Los respaldos automáticos quedan en `backups\`; se restauran con `pg_restore` (incluido en `pgsql\bin`) contra la instancia local usando la contraseña de `config\desktop.json`.

## Estructura

- `src/SistemaDDJ.Web/Modules/<Modulo>/`: módulos de negocio (`PublicApi`, `Entities`, `Data`, `Features`, `Pages`).
- `src/SistemaDDJ.Web/Infrastructure/Persistence/`: helpers de persistencia, datos de prueba, `DatabaseMigrator` (orden de migraciones) e integración entre esquemas.
- `src/SistemaDDJ.Desktop/`: host de escritorio WinForms + WebView2 que arranca PostgreSQL portable, aplica migraciones y sirve la app web localmente.
- `deploy/`: scripts de preparación/publicación e instalador Inno Setup.
- `docs/ai/`: contexto y convenciones del proyecto para asistentes de IA. Ver `docs/ai/ARCHITECTURE.md`.
