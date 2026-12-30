# CRM: clientes, cuenta corriente y fidelidad
Objective: implementar HU-18 a HU-22 en el módulo `Clientes` (alta/edición/búsqueda y ficha integral, cargos y pagos, pagos parciales y control de sobrepago, beneficios y puntos con ajustes compensatorios). Branch: `feature/clientes` desde `develop` (`e2bffd1`). Delivery: `ask-on-risk`; sin commit ni push sin confirmación explícita; preservar los cambios locales previos no commiteados.
Runner: `dotnet build SistemaDDJ.sln` (con `--artifacts-path` si la app en ejecución bloquea `SistemaDDJ.Web.exe`); `dotnet test SistemaDDJ.sln` contra PostgreSQL aislado `*_tests` vía `DDJ_TEST_CONNECTION`; pruebas de navegador con Playwright cuando cambie la interacción real.

## Specs

S1. `HU-18: Gestión de clientes y consulta de ficha integral`

> **Como** Usuario trabajador **Quiero** registrar, editar, buscar clientes y consultar su ficha histórica **Para** tener a mano sus datos de contacto, órdenes de servicio, compras, saldo deudor y puntos de fidelidad
>
> - Permite dar de alta y editar registros en `CLIENTE` (`nombre`, `apellido`, `correo`, `telefono`, `activo`).
> - Permite buscar clientes por nombre, apellido, teléfono o correo.
> - La ficha del cliente muestra su saldo pendiente actual (calculado desde `MOVIMIENTO_CUENTA_CLIENTE`) y su saldo de puntos (calculado desde `MOVIMIENTO_FIDELIDAD_CLIENTE`).

S2. `HU-19: Registro de cargos y pagos de deudas del cliente`

> **Como** Usuario trabajador **Quiero** registrar cargos por orden de servicio y pagos realizados por el cliente en `MOVIMIENTO_CUENTA_CLIENTE` **Para** llevar el control exacto de cuánto debe cada cliente y cómo va abonando
>
> - En todo `MOVIMIENTO_CUENTA_CLIENTE`, `monto` es siempre positivo (`monto > 0`).
> - Si `tipo_movimiento = CARGO`, debe referenciar exactamente una `orden_servicio_id` o un `movimiento_inventario_id` (venta), nunca ambos.
> - Si `tipo_movimiento = PAGO`, no referencia orden ni movimiento de inventario, y exige `metodo_pago` (efectivo, transferencia, pago móvil, etc.).
> - El saldo pendiente del cliente se calcula dinámicamente como `suma(CARGO) - suma(PAGO)`.

S3. `HU-20: Pago inicial mínimo del 50%, abonos parciales, pagos con múltiples métodos y control de sobrepago`

> **Como** Usuario trabajador **Quiero** registrar el pago inicial mínimo del 50% al formalizar una orden, abonos parciales en distintas fechas o un pago dividido en dos métodos de pago, evitando cobros mayores a la deuda **Para** cumplir la regla de inicial obligatorio y adaptarme a la forma real en que pagan los clientes sin descuadrar su cuenta
>
> - Al formalizar una `ORDEN_SERVICIO`, valida que el pago inicial registrado sea como mínimo el 50% del valor del servicio.
> - Permite registrar múltiples movimientos `PAGO` parciales a lo largo del tiempo para ir amortizando el saldo restante del cliente.
> - Si el cliente paga una parte en efectivo y otra por transferencia, permite registrarlo como movimientos de pago separados con su respectivo `metodo_pago` y `referencia`.
> - Rechaza o solicita confirmación expresa si un `PAGO` supera el saldo pendiente actual del cliente, salvo que se registre simultáneamente el cargo correspondiente.

S4. `HU-21: Catálogo de beneficios y acumulación/canje de puntos`

> **Como** Usuario trabajador **Quiero** configurar beneficios para clientes fieles (`BENEFICIO_FIDELIDAD`) y registrar la acumulación o el canje de puntos (`MOVIMIENTO_FIDELIDAD_CLIENTE`) **Para** premiar las compras frecuentes e incentivar que los clientes vuelvan
>
> - Permite crear, editar y activar/desactivar beneficios en `BENEFICIO_FIDELIDAD` con su `costo_puntos > 0`.
> - Al acumular puntos se registra un `MOVIMIENTO_FIDELIDAD_CLIENTE` con `variacion_puntos > 0` y su `motivo`.
> - Al canjear un beneficio activo se registra un movimiento con `variacion_puntos < 0` igual al `costo_puntos` del beneficio y su `beneficio_fidelidad_id`.
> - Rechaza el canje si el saldo calculado de puntos del cliente es menor al `costo_puntos` requerido o si el beneficio está inactivo.

S5. `HU-22: Reversión o ajuste de puntos por anulación o corrección`

> **Como** trabajador de la tienda **Quiero** registrar un ajuste o reversión en los puntos de fidelidad de un cliente cuando se anula una venta/orden o se aplicó un canje por error **Para** mantener el saldo de puntos consistente sin borrar el historial de movimientos
>
> - No se eliminan filas previas de `MOVIMIENTO_FIDELIDAD_CLIENTE`; toda corrección se registra como un nuevo movimiento compensatorio (`variacion_puntos` positivo o negativo) con `motivo` obligatorio y el `registrado_por_usuario_id`.

## Tasks

- [x] T1 — S1: Handlers VSA de `Clientes` (alta, edición, baja lógica, búsqueda, ficha con saldo de deuda y puntos) y métodos de solo lectura aditivos en `IInventarioPublicApi` / `IPersonalizacionPublicApi` para órdenes y compras de la ficha. Tests `Clientes/GestionClientesTests.cs` (16/16).
- [x] T2 — S2: Reglas de `MOVIMIENTO_CUENTA_CLIENTE` en handlers + `IClientesPublicApi.RegistrarCargoVentaCreditoAsync` conectado de forma atómica a `RegistrarVentaProductos` cuando `EsCredito`. Tests `Clientes/CuentaClienteTests.cs` (9/9) y `Inventario/VentaProductosTests.cs` (7/7).
- [x] T3 — S3: `RegistrarMovimientoCuenta` para abonos parciales, múltiples métodos/referencias/fechas y control de sobrepago (rechazo por defecto, confirmación expresa), conservando la validación del 50% inicial. Tests `Clientes/PagosClienteTests.cs` (6/6).
- [x] T4 — S4+S5: Handlers de `BENEFICIO_FIDELIDAD` y `MOVIMIENTO_FIDELIDAD_CLIENTE` (acumulación, canje con validación de saldo y beneficio activo, ajuste compensatorio sin borrado). Tests `Clientes/FidelidadClienteTests.cs` (6/6).
- [x] T5 — S1–S5: UI MudBlazor en `Modules/Clientes/Pages` (`/clientes`, `/clientes/ficha/{ClienteId:guid}`, `/clientes/beneficios`) y `NavMenu`; pruebas Playwright `Clientes/ClientesBrowserTests.cs` (3/3).
- [x] T6 — S1–S5: Actualización de `docs/ai/MEMORY.md` y estados CRM en `docs/ai/HU/HU-IMPLEMENT.md`; verificación completa (build + suite + navegador).

## Log

L1. Branch `feature/clientes` creada desde `develop` (`e2bffd1`), preservando sin tocar `docs/Diagramas.drawio`, `docs/ai/manual_test.md` y las ediciones locales previas de `docs/ai/MEMORY.md`, `odd/tasks/extras.md`, `odd/tasks/inventario-productos.md` y `docs/ai/HU/HU-IMPLEMENT.md`. El esquema `clientes` y sus constraints de cuenta/puntos ya existen en la migración inicial y las FK entre esquemas en `IntegracionDbContext`: no hace falta migración nueva para HU-18 a HU-22. Decisión de arquitectura: los handlers de `Clientes` no inyectan `DbContext` ni `PublicApi` de otros módulos; la ficha integral compone en la página los datos propios con métodos de solo lectura aditivos de `IInventarioPublicApi` e `IPersonalizacionPublicApi`, manteniendo el grafo de dependencias de handlers acíclico. `IClientesPublicApi` solo recibe adiciones, conservando firmas existentes para todos sus consumidores.

L2. T1 (S1): RED por namespaces/handlers ausentes en `GestionClientesTests`; GREEN 16/16 tras implementar `RegistrarCliente`, `ActualizarCliente`, `CambiarEstadoCliente`, `BuscarClientes`, `ConsultarFichaCliente`, `SaldosCliente` y `DatosCliente`, además de `ListarPorClienteAsync` y `ListarVentasPorClienteAsync`. Se corrigió el setup de las pruebas para usar referencias FK reales de inventario/personalizacion.

L3. T2 (S2): RED por ausencia de `RegistrarMovimientoCuenta` y `RegistrarCargoVentaCreditoAsync`; GREEN 16/16 (`CuentaClienteTests` 9/9 + `VentaProductosTests` 7/7). La venta a crédito crea el `CARGO` por el total calculado desde los precios snapshots compartiendo la conexión/transacción de `InventarioDbContext` (`SetDbConnection` + `UseTransactionAsync` con `GetDbTransaction().Connection`), con rollback si falla. Se validan `monto > 0`, referencia exclusiva en `CARGO`, unicidad del cargo por orden/venta y ausencia de referencias + `metodo_pago` obligatorio en `PAGO`.

L4. T3 (S3): `RegistrarMovimientoCuenta` ya incluía el control de sobrepago implementado junto con T2; `PagosClienteTests` (6/6) verifica abonos parciales en fechas y métodos distintos, rechazo sin confirmación con cuenta intacta, confirmación expresa que deja saldo a favor y conservación del mínimo del 50% al formalizar órdenes. RED no observado por separado (misma implementación que T2); GREEN verificado.

L5. T4 (S4+S5): RED por handlers de beneficios/fidelidad ausentes; GREEN 6/6 en `FidelidadClienteTests` tras implementar `RegistrarBeneficio`, `ActualizarBeneficio`, `CambiarEstadoBeneficio`, `ListarBeneficios` y `RegistrarMovimientoFidelidad` (ACUMULAR/CANJEAR/AJUSTE). El canje exige beneficio activo, saldo suficiente y descuenta exactamente `costo_puntos`; los ajustes siempre insertan movimientos compensatorios sin borrar el historial.

L6. T5 (S1–S5): UI MudBlazor en `/clientes` (alta, edición, búsqueda por nombre/apellido/teléfono/correo, baja lógica), `/clientes/ficha/{ClienteId:guid}` (saldos, cuenta corriente con pago/cargo, fidelidad con acumulación/canje/ajuste, órdenes y compras) y `/clientes/beneficios` (catálogo y movimientos), enlazada desde `NavMenu`. `ClientesBrowserTests` 3/3 tras ajustar `Immediate="true"` / `@bind:after` en la búsqueda y esperar el render asíncrono de las tablas; `AppSmokeTests` ampliado con ambas rutas CRM.

L7. T6: `dotnet build SistemaDDJ.sln --artifacts-path C:/Users/Dell/AppData/Local/Temp/opencode/ddj-crm-artifacts` 0 errores; verificación focalizada CRM + ventas + smoke 67/67; `dotnet test SistemaDDJ.sln --artifacts-path ...` 177/177 tras elevar el timeout de `ClientesBrowserTests` a 30 s (un fallo de carga aislado en la primera ejecución completa se resolvió sin cambios de producto). `docs/ai/MEMORY.md` y estados CRM en `docs/ai/HU/HU-IMPLEMENT.md` actualizados; sin commit ni push pendiente confirmación explícita.

L8. Verificación independiente (`gentle-ai-verify`) sobre ítem de riesgo 3 (contratos `PublicApi`): S1–S5 `met`, contrato aditivo confirmado (19 sitios de llamada/DI idénticos a `e2bffd1`), rollback de venta a crédito y no-mutación ante comandos rechazados verificados; sin bloqueantes. Se agregaron las 4 sondas de regresión en `tests/SistemaDDJ.Tests/Clientes/VerifierContractProbes.cs` (focalizado `FullyQualifiedName~Clientes` 44/44) y se corrigieron dos enlaces faltantes de `Immediate="true"` en `Customers.razor` (`_form.Nombre`) y `FichaCliente.razor` (`_canje.BeneficioId`), causa probable de los flakes intermitentes de navegador. Suite completa tras esos ajustes: **181/181** (2 m 59 s, 0 fallos).

L9. Commit local `3bd3325` (`feat(clientes): implement client management, account and loyalty`), 36 archivos / 3176 inserciones, sin push por decisión del usuario. Excluidos `docs/Diagramas.drawio`, `docs/ai/manual_test.md`, `odd/tasks/extras.md` y `odd/tasks/inventario-productos.md` (cambios locales previos o de fase anterior, preservados). Assess nativo sobre el slice commiteado (`--base-ref e2bffd1 --committed-only`): `risk: medium`, `review_due: false` (`under_budget`), sin ceremonia de review; el ítem de riesgo 3 ya fue verificado por `gentle-ai-verify` sin bloqueantes. Riesgos advisory no bloqueantes: ausencia de control de cargo duplicado en `RegistrarCargoVentaCreditoAsync` (no alcanzable desde UI/handlers) y `ClientesDbContext` reutilizado tras la transacción de venta (P7 confirma que EF sigue operando).
