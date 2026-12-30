---
hu: HU-16
titulo: Cancelación de orden de servicio con consumo de insumos ya realizado
epica: Casos especiales de personalización
modulo: Personalizacion
estado: Pendiente
rama: feature/personalizacion
---

# HU-16: Cancelación de orden de servicio con consumo de insumos ya realizado

## 1. Descripción

Gestionar la cancelación de una orden de servicio formalizada (que ya tiene su `CARGO` y pago inicial `>= 50%`), diferenciando si ya tuvo consumo/merma de insumos en taller o si se cancela antes de consumir materiales, ajustando el `CARGO` de la orden en `MOVIMIENTO_CUENTA_CLIENTE`.

## 2. Cómo se va a implementar (según `AGENTS.md`)

- Módulo dueño: `src/SistemaDDJ.Web/Modules/Personalizacion`.
- Colaboración por `PublicApi/`:
  - `IInventarioPublicApi`: verificar si la orden tiene movimientos de `CONSUMO` o `MERMA` asociados. Nunca revierte automáticamente el inventario.
  - `IClientesPublicApi`: obtener total pagado/cargo de la orden y ajustar el `CARGO` de la orden en `MOVIMIENTO_CUENTA_CLIENTE` dentro de la misma transacción:
    - **Con consumo/merma realizado:** se retiene el pago inicial abonado para cubrir costos y el `CARGO` de la orden se actualiza exactamente al monto abonado/retenido con nota de auditoría, dejando al cliente con saldo pendiente `0` por esa orden.
    - **Sin consumo ni merma:** permite indicar el monto a retener (`0 <= montoRetenido <= montoPagado`). Si `montoRetenido > 0`, actualiza el `CARGO` de la orden a `montoRetenido`; si `montoRetenido == 0`, elimina/anula el `CARGO` de la orden (para respetar `ck_cuenta_monto: monto > 0`), dejando el anticipo pagado como saldo a favor del cliente.
- Caso de uso `Modules/Personalizacion/Features/CancelarOrdenServicio/CancelarOrdenServicio.cs`:
  - Cambia el estado de la orden a `CANCELADO`, registra el motivo en `notas` y devuelve advertencia explícita si existían consumos/mermas en taller.

## 3. Archivos a crear o modificar

- `src/SistemaDDJ.Web/Modules/Clientes/PublicApi/IClientesPublicApi.cs` y `ClientesPublicApi.cs`: ajuste/anulación del `CARGO` de una orden cancelada.
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/CancelarOrdenServicio/CancelarOrdenServicio.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/PersonalizacionModule.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Pages/OrdenesServicio.razor`: diálogo/acción de cancelación con advertencia de insumos consumidos.
- `tests/SistemaDDJ.Tests/Personalizacion/CancelacionOrdenTests.cs`

## 4. Decisiones cerradas

- No se revierten automáticamente los insumos consumidos o mermados al cancelar.
- El ajuste en `MOVIMIENTO_CUENTA_CLIENTE` actualiza el `CARGO` de la orden al valor retenido (o lo anula si el valor retenido es `0`), manteniendo el esquema del MER intacto.

## 5. Pruebas a crear (`tests/SistemaDDJ.Tests/Personalizacion/CancelacionOrdenTests.cs`)

- `CancelarOrden_ConConsumoDeInsumos_AdvierteNoRevierteStockYIgualaCargoAlInicial dejandoDeudaCero`.
- `CancelarOrden_SinConsumo_ConRetencionParcial_ActualizaCargoAlMontoRetenido`.
- `CancelarOrden_SinConsumo_AnulandoCargoTotalmente_EliminaCargoYDejaAbonoAFavor`.
- `CancelarOrden_YaEntregadaOCancelada_EsRechazada`.

## 6. Tasks

- [ ] **Red:** escribir `CancelacionOrdenTests.cs` y comprobar que falla.
- [ ] Ampliar `IClientesPublicApi` para ajustar/anular el `CARGO` de la orden en transacción compartida.
- [ ] **Green:** implementar `CancelarOrdenServicio` y registrarlo en `PersonalizacionModule`.
- [ ] Integrar la acción de cancelación en `/personalizacion/ordenes`.
- [ ] Ejecutar `dotnet test`, actualizar `HU-IMPLEMENT.md` y `MEMORY.md`, y hacer commit (`feat(personalizacion): HU-16 ...`).
