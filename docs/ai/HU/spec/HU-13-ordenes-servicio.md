---
hu: HU-13
titulo: Creación, edición y cambio de estado de órdenes de servicio
epica: Gestión de órdenes de servicio, planillas y calendario
modulo: Personalizacion
estado: Pendiente
rama: feature/personalizacion
---

# HU-13: Creación, edición y cambio de estado de órdenes de servicio

## 1. Descripción

Crear, editar (mientras esté abierta en `PENDIENTE` o `EN_PROCESO`) y avanzar el estado de las órdenes de servicio (`ORDEN_SERVICIO`) con sus líneas (`DETALLE_ORDEN_SERVICIO`) y técnicas por línea (`LINEA_ORDEN_TECNICA`). Para formalizar/crear la orden se exige un pago inicial mínimo del 50% de `total_cotizado`, registrando atómicamente el `CARGO` y el `PAGO` inicial en `MOVIMIENTO_CUENTA_CLIENTE`.

## 2. Cómo se va a implementar (según `AGENTS.md`)

- Módulo dueño: `src/SistemaDDJ.Web/Modules/Personalizacion`.
- Colaboración entre módulos por `PublicApi/`:
  - `IAccesoPublicApi`: validar usuario creador y usuario asignado opcional.
  - `IClientesPublicApi`: validar cliente activo y exponer `RegistrarCargoYPagoInicialOrdenAsync(...)` que participe en la misma conexión/transacción PostgreSQL para crear el `CARGO` (`monto = total_cotizado`, `orden_servicio_id`) y el `PAGO` inicial (`monto >= 50%`, `metodo_pago`, `referencia`).
  - `IInventarioPublicApi` (nuevo en `Modules/Inventario/PublicApi`): listar insumos activos y verificar que un `insumo_id` opcional exista y sea de tipo `INSUMO`.
- Casos de uso en `Modules/Personalizacion/Features/`:
  - `CrearOrdenServicio`: calcula `total_cotizado = SUM(cantidad * precio_unitario)`, exige `total_cotizado > 0`, `vence_en >= solicitado_en`, al menos una línea, técnicas activas y `pago_inicial >= round(total_cotizado * 0.5m, 2)` con `metodo_pago` obligatorio; guarda orden, líneas, técnicas y cargo/pago inicial en una sola transacción.
  - `ActualizarOrdenServicio`: permite editar notas, fecha de entrega, usuario asignado y líneas de detalle solo cuando el estado es `PENDIENTE` o `EN_PROCESO`.
  - `CambiarEstadoOrdenServicio`: permite avanzar de estado (`PENDIENTE` -> `EN_PROCESO` -> `LISTO` -> `ENTREGADO`); al pasar a `LISTO` o `ENTREGADO` permite definir `total_final` (por defecto `total_cotizado`) sin modificar `total_cotizado`.

## 3. Archivos a crear o modificar

- `src/SistemaDDJ.Web/Modules/Inventario/PublicApi/IInventarioPublicApi.cs` e implementación en `Modules/Inventario/Features/InventarioPublicApi.cs`.
- `src/SistemaDDJ.Web/Modules/Clientes/PublicApi/IClientesPublicApi.cs` y `ClientesPublicApi.cs`: método para registrar cargo y pago inicial compartiendo transacción.
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/CrearOrdenServicio/CrearOrdenServicio.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ActualizarOrdenServicio/ActualizarOrdenServicio.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/CambiarEstadoOrdenServicio/CambiarEstadoOrdenServicio.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ConsultarOrdenesServicio/ConsultarOrdenesServicio.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Pages/OrdenesServicio.razor` (`/personalizacion/ordenes`)
- `tests/SistemaDDJ.Tests/Personalizacion/OrdenesServicioTests.cs`

## 4. Decisiones cerradas

- Líneas solo editables en `PENDIENTE` o `EN_PROCESO`.
- Pago inicial obligatorio `>= 50%` del `total_cotizado` al crear la orden, registrado en `MOVIMIENTO_CUENTA_CLIENTE` en la misma transacción.
- Al cerrar la orden (`LISTO` / `ENTREGADO`), `total_final` se guarda solo en `ORDEN_SERVICIO` sin alterar automáticamente la cuenta del cliente.

## 5. Pruebas a crear (`tests/SistemaDDJ.Tests/Personalizacion/OrdenesServicioTests.cs`)

- `CrearOrden_ConPagoInicialMinimo50Porciento_GeneraNumeroOrdenCargoYPagoInicial`.
- `CrearOrden_ConPagoInicialMenorAl50Porciento_EsRechazada`.
- `CrearOrden_ConTecnicaInactivaOFechaVencimientoInvalida_EsRechazada`.
- `ActualizarOrden_EnPendienteOEnProceso_ActualizaLineasYTecnicas`.
- `ActualizarOrden_EnEstadoListoOEntregado_EsRechazada`.
- `CambiarEstadoOrden_AvanzaEstadosYGuardaTotalFinalSinModificarTotalCotizado`.

## 6. Tasks

- [ ] **Red:** escribir `OrdenesServicioTests.cs` y comprobar que falla.
- [ ] Crear `IInventarioPublicApi` y ampliar `IClientesPublicApi` para el cargo + pago inicial en transacción compartida.
- [ ] **Green:** implementar `CrearOrdenServicio`, `ActualizarOrdenServicio`, `CambiarEstadoOrdenServicio` y `ConsultarOrdenesServicio`.
- [ ] Crear la pantalla `/personalizacion/ordenes` con MudBlazor (`MudAutocomplete` para cliente, insumo y técnicas).
- [ ] Ejecutar `dotnet test`, actualizar `HU-IMPLEMENT.md` y `MEMORY.md`, y hacer commit (`feat(personalizacion): HU-13 ...`).
