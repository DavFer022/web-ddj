---
hu: HU-15
titulo: Prenda aportada por el cliente y diferencia entre insumo previsto vs consumido
epica: Casos especiales de personalización
modulo: Personalizacion
estado: Pendiente
rama: feature/personalizacion
---

# HU-15: Prenda aportada por el cliente y diferencia entre insumo previsto vs consumido

## 1. Descripción

Permitir registrar líneas de servicio sobre prendas aportadas por el cliente (con `notas` de la prenda recibida e `insumo_id` de personalización previsto), consultar la comparativa entre los insumos planificados en `DETALLE_ORDEN_SERVICIO` y los efectivamente descontados en `MOVIMIENTO_INVENTARIO` (`CONSUMO` / `MERMA`), y actualizar `total_final` al cerrar la orden conservando `total_cotizado`.

## 2. Cómo se va a implementar (según `AGENTS.md`)

- Módulo dueño: `src/SistemaDDJ.Web/Modules/Personalizacion`.
- Colaboración con `Inventario` por `IInventarioPublicApi`:
  - Método `ObtenerConsumosPorOrdenAsync(Guid ordenServicioId)` que devuelve los movimientos de `CONSUMO` y `MERMA` registrados para esa orden agrupados por insumo y en detalle, sin que `Personalizacion` acceda a `InventarioDbContext`.
- Caso de uso `Modules/Personalizacion/Features/ConsultarTrazabilidadInsumosOrden/ConsultarTrazabilidadInsumosOrden.cs` y cierre con `total_final`:
  - Compara por cada insumo: cantidad prevista en `DETALLE_ORDEN_SERVICIO` vs cantidad consumida (`CONSUMO`) y mermada (`MERMA`) en `Inventario`, mostrando la diferencia.
  - Permite cerrar/actualizar `total_final` en `ORDEN_SERVICIO` conservando intacto `total_cotizado` y calculando la variación (`total_final - total_cotizado`), sin tocar automáticamente la cuenta del cliente.

## 3. Archivos a crear o modificar

- `src/SistemaDDJ.Web/Modules/Inventario/PublicApi/IInventarioPublicApi.cs` y `InventarioPublicApi.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Features/ConsultarTrazabilidadInsumosOrden/ConsultarTrazabilidadInsumosOrden.cs`
- `src/SistemaDDJ.Web/Modules/Personalizacion/Pages/OrdenesServicio.razor`: sección/detalle de comparativa previsto vs consumido y cierre con `total_final`.
- `tests/SistemaDDJ.Tests/Personalizacion/PrendaClienteYConsumosTests.cs`

## 4. Decisiones cerradas

- `total_final` solo se guarda en `ORDEN_SERVICIO` conservando `total_cotizado`; la cuenta del cliente no se modifica automáticamente por esa variación.
- Se pueden registrar múltiples consumos en `Inventario` para una misma orden y la comparativa consolida lo previsto frente a todos los consumos/mermas reales.

## 5. Pruebas a crear (`tests/SistemaDDJ.Tests/Personalizacion/PrendaClienteYConsumosTests.cs`)

- `RegistrarOrdenConPrendaDelCliente_GuardaNotasDePrendaEInsumoPrevisto`.
- `ConsultarTrazabilidadInsumos_ComparaPrevistoContraMultiplesConsumosYMermasReales`.
- `CerrarOrdenConVariacionDePrecio_ActualizaTotalFinalConservandoTotalCotizadoSinAlterarCuentaCliente`.

## 6. Tasks

- [ ] **Red:** escribir `PrendaClienteYConsumosTests.cs` y comprobar que falla.
- [ ] Exponer la consulta de consumos/mermas por orden en `IInventarioPublicApi`.
- [ ] **Green:** implementar `ConsultarTrazabilidadInsumosOrden` y el ajuste de `total_final`.
- [ ] Mostrar la comparativa previsto vs consumido en la vista de detalle de la orden.
- [ ] Ejecutar `dotnet test`, actualizar `HU-IMPLEMENT.md` y `MEMORY.md`, y hacer commit (`feat(personalizacion): HU-15 ...`).
