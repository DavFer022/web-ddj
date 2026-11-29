---
hu: HU-11
titulo: Catálogo de técnicas de personalización
epica: Técnicas de personalización
modulo: Personalizacion
estado: Pendiente
rama: feature/personalizacion
---

# HU-11: Catálogo de técnicas de personalización

## 1. Descripción

Permitir registrar, editar, listar y activar/desactivar técnicas de personalización (`TECNICA_PERSONALIZACION` en el esquema `personalizacion`) con `nombre` único (sin distinguir mayúsculas/minúsculas).

## 2. Cómo se va a implementar (según `AGENTS.md`)

- Módulo dueño: `src/SistemaDDJ.Web/Modules/Personalizacion`.
- Casos de uso en `Modules/Personalizacion/Features/` (vertical slices):
  - `RegistrarTecnica`: crea una técnica activa validando nombre obligatorio y único (`ToLower()`).
  - `ActualizarTecnica`: actualiza nombre y descripción validando unicidad frente a otras técnicas.
  - `CambiarEstadoTecnica`: activa o desactiva (`activo = false`) sin borrar filas para no romper `LINEA_ORDEN_TECNICA` históricas.
  - `ListarTecnicas`: lista todas o solo las activas (para el selector de líneas de orden en HU-13).
- UI en `Modules/Personalizacion/Pages/TecnicasPersonalizacion.razor` (`/personalizacion/tecnicas`) con MudBlazor (formulario en bloque superior + tabla de técnicas debajo).

## 3. Archivos a crear o modificar

- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/RegistrarTecnica/RegistrarTecnica.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ActualizarTecnica/ActualizarTecnica.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/CambiarEstadoTecnica/CambiarEstadoTecnica.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ListarTecnicas/ListarTecnicas.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/PersonalizacionModule.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Pages/TecnicasPersonalizacion.razor`
- `src/SistemaDDJ.Web/Components/Layout/NavMenu.razor`
- `tests/SistemaDDJ.Tests/Personalizacion/TecnicasPersonalizacionTests.cs`

## 4. Decisiones cerradas

- Unicidad de `nombre` insensible a mayúsculas/minúsculas.
- Baja lógica (`activo = false`); las técnicas inactivas no se ofrecen al crear/editar órdenes de servicio.

## 5. Pruebas a crear (`tests/SistemaDDJ.Tests/Personalizacion/TecnicasPersonalizacionTests.cs`)

- `RegistrarTecnica_CreaTecnicaActiva`.
- `RegistrarTecnica_RechazaNombreDuplicadoSinDistinguirMayusculas`.
- `ActualizarTecnica_ModificaNombreYDescripcion`.
- `CambiarEstadoTecnica_DesactivaYExcluyeDeListadoActivo`.

## 6. Tasks

- [ ] **Red:** escribir `TecnicasPersonalizacionTests.cs` y comprobar que falla.
- [ ] **Green:** implementar `RegistrarTecnica`, `ActualizarTecnica`, `CambiarEstadoTecnica` y `ListarTecnicas`, y registrarlos en `PersonalizacionModule`.
- [ ] Crear la pantalla `/personalizacion/tecnicas` con MudBlazor y enlazarla en `NavMenu.razor`.
- [ ] Ejecutar `dotnet test`, actualizar `HU-IMPLEMENT.md` y `MEMORY.md`, y hacer commit (`feat(personalizacion): HU-11 ...`).
