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

## Estructura

- `src/SistemaDDJ.Web/Modules/<Modulo>/`: módulos de negocio (`PublicApi`, `Entities`, `Data`, `Features`, `Pages`).
- `src/SistemaDDJ.Web/Infrastructure/Persistence/`: helpers de persistencia, datos de prueba e integración entre esquemas.
- `docs/ai/`: contexto y convenciones del proyecto para asistentes de IA. Ver `docs/ai/ARCHITECTURE.md`.
