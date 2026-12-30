---
hu: HU-14
titulo: Calendario de pedidos actuales y alertas de vencimiento
epica: Gestión de órdenes de servicio, planillas y calendario
modulo: Personalizacion
estado: Pendiente
rama: feature/personalizacion
---

# HU-14: Calendario de pedidos actuales y alertas de vencimiento

## 1. Descripción

Visualizar las órdenes de servicio activas en un calendario mensual ubicadas según su fecha de entrega (`vence_en`), diferenciando visualmente su `estado` y resaltando las órdenes vencidas aún no entregadas y las que vencen en los próximos 7 días.

## 2. Cómo se va a implementar (según `AGENTS.md`)

- Módulo dueño: `src/SistemaDDJ.Web/Modules/Personalizacion`.
- Caso de uso `Modules/Personalizacion/Features/ConsultarCalendarioPedidos/ConsultarCalendarioPedidos.cs`:
  - Recibe fecha de referencia (`hoy`), año/mes a consultar y filtro opcional de estado.
  - Devuelve las órdenes activas (`PENDIENTE`, `EN_PROCESO`, `LISTO`) o del mes clasificadas con su nivel de alerta:
    - `VENCIDA`: `estado` distinto de `ENTREGADO`/`CANCELADO` y `vence_en.Date < hoy.Date`.
    - `PROXIMA_A_VENCER`: `estado` distinto de `ENTREGADO`/`CANCELADO` y `vence_en.Date` entre `hoy.Date` y `hoy.Date.AddDays(7)`.
    - `EN_TIEMPO`: resto de órdenes activas.
  - Incluye conteos de resumen para las tarjetas de alerta superiores.
- UI en `Modules/Personalizacion/Pages/Customization.razor` (`/personalizacion`):
  - Tarjetas superiores con alertas (Vencidas, Vencen en 7 días, En proceso).
  - Grilla mensual interactiva (navegación mes anterior / siguiente / hoy) con chips por pedido coloreados según estado y alerta.

## 3. Archivos a crear o modificar

- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ConsultarCalendarioPedidos/ConsultarCalendarioPedidos.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/PersonalizacionModule.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Pages/Customization.razor`
- `tests/SistemaDDJ.Tests/Personalizacion/CalendarioPedidosTests.cs`

## 4. Decisiones cerradas

- Formato visual: grilla mensual interactiva + tarjetas de alertas (vencidas y próximos 7 días) en la parte superior.
- Las órdenes `ENTREGADO` y `CANCELADO` nunca se marcan como vencidas ni próximas a vencer.

## 5. Pruebas a crear (`tests/SistemaDDJ.Tests/Personalizacion/CalendarioPedidosTests.cs`)

- `ConsultarCalendario_ClasificaOrdenesVencidasYProximasAVencerEn7Dias`.
- `ConsultarCalendario_ExcluyeEntregadasYCanceladasDeAlertasDeVencimiento`.
- `ConsultarCalendario_AgrupaPedidosPorFechaDeEntrega`.

## 6. Tasks

- [ ] **Red:** escribir `CalendarioPedidosTests.cs` y comprobar que falla.
- [ ] **Green:** implementar `ConsultarCalendarioPedidos` y registrarlo en `PersonalizacionModule`.
- [ ] Construir la vista `/personalizacion` con tarjetas de alertas y grilla mensual en MudBlazor.
- [ ] Ejecutar `dotnet test`, actualizar `HU-IMPLEMENT.md` y `MEMORY.md`, y hacer commit (`feat(personalizacion): HU-14 ...`).
