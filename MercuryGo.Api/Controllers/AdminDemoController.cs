using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MercuryGo.Api.Auth;
using MercuryGo.Api.Data;
using MercuryGo.Api.Domain.Entities;

namespace MercuryGo.Api.Controllers;

/// <summary>
/// Controlador administrativo para restablecer la base de datos y el caché del backend
/// al estado limpio inicial del recorrido de demostración. Protegido exclusivamente para rol ADMIN.
/// </summary>
[ApiController]
[Authorize(Roles = RolCodigos.Admin)]
[Route("api/admin")]
public sealed class AdminDemoController(
    MercuryGoDbContext db,
    IMemoryCache? cache = null) : ControllerBase
{
    private const long MaxPedidoSemillaId = 5;
    private const long MaxProductoSemillaId = 6;
    private const long MaxClienteSemillaId = 3;
    private const long MaxUsuarioSemillaId = 5;

    /// <summary>
    /// Elimina pedidos, notificaciones, cobros, intentos, pagos CC, operaciones de idempotencia
    /// y altas de prueba acumuladas; restaura los datos semilla (productos 1..6, pedidos 1..5,
    /// usuarios 1..5) y limpia la caché en memoria del backend, conservando dispositivos push
    /// y refresh tokens de los usuarios semilla.
    /// </summary>
    [HttpPost("reset-demo")]
    public async Task<IActionResult> ResetDemo(CancellationToken ct)
    {
        var usaTransaccion = db.Database.IsRelational();
        await using var tx = usaTransaccion
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        // 1. Limpiar tablas transaccionales acumuladas en pruebas
        var notificaciones = await db.Notificaciones.ToListAsync(ct);
        db.Notificaciones.RemoveRange(notificaciones);

        var operaciones = await db.OperacionesProcesadas.ToListAsync(ct);
        db.OperacionesProcesadas.RemoveRange(operaciones);

        var cobros = await db.CobrosPedido.ToListAsync(ct);
        db.CobrosPedido.RemoveRange(cobros);

        var intentos = await db.IntentosEntrega.ToListAsync(ct);
        db.IntentosEntrega.RemoveRange(intentos);

        var pagosCc = await db.PagosCuentaCorriente.ToListAsync(ct);
        db.PagosCuentaCorriente.RemoveRange(pagosCc);

        // 2. Eliminar pedidos creados en pruebas (Id > 5) y sus detalles
        var detallesExtra = await db.DetallesPedido
            .Where(d => d.PedidoId > MaxPedidoSemillaId || d.ProductoId > MaxProductoSemillaId)
            .ToListAsync(ct);
        db.DetallesPedido.RemoveRange(detallesExtra);

        var pedidosExtra = await db.Pedidos
            .Where(p => p.Id > MaxPedidoSemillaId)
            .ToListAsync(ct);
        db.Pedidos.RemoveRange(pedidosExtra);

        // 3. Restaurar usuarios semilla (1..5) antes de borrar clientes/usuarios extra
        var usuariosSemilla = await db.Usuarios
            .Where(u => u.Id <= MaxUsuarioSemillaId)
            .ToListAsync(ct);
        foreach (var u in usuariosSemilla)
        {
            u.Activo = true;
            u.RolId = u.Id switch
            {
                1 => 1,
                2 => 2,
                3 => 3,
                4 => 4,
                _ => null
            };
            u.ClienteId = u.Id == 4 ? 1 : null;
        }

        // 4. Eliminar entidades extra creadas durante pruebas (respetando FKs)
        var usuariosExtraIds = await db.Usuarios
            .Where(u => u.Id > MaxUsuarioSemillaId)
            .Select(u => u.Id)
            .ToListAsync(ct);

        if (usuariosExtraIds.Count > 0)
        {
            var pushExtra = await db.DispositivosPush
                .Where(d => usuariosExtraIds.Contains(d.UsuarioId))
                .ToListAsync(ct);
            db.DispositivosPush.RemoveRange(pushExtra);

            var refreshExtra = await db.RefreshTokens
                .Where(r => usuariosExtraIds.Contains(r.UsuarioId))
                .ToListAsync(ct);
            db.RefreshTokens.RemoveRange(refreshExtra);

            var usuariosExtra = await db.Usuarios
                .Where(u => u.Id > MaxUsuarioSemillaId)
                .ToListAsync(ct);
            db.Usuarios.RemoveRange(usuariosExtra);
        }

        var clientesExtra = await db.Clientes
            .Where(c => c.Id > MaxClienteSemillaId)
            .ToListAsync(ct);
        db.Clientes.RemoveRange(clientesExtra);

        var productosExtra = await db.Productos
            .Where(p => p.Id > MaxProductoSemillaId)
            .ToListAsync(ct);
        db.Productos.RemoveRange(productosExtra);

        // 5. Restaurar productos semilla (1..6) con stock suficiente
        var productosSemilla = await db.Productos
            .Where(p => p.Id <= MaxProductoSemillaId)
            .ToListAsync(ct);
        foreach (var producto in productosSemilla)
        {
            producto.StockActual = 150;
            producto.Disponible = true;
            producto.Activo = true;
        }

        // 6. Restaurar pedidos semilla (1..5) y sus detalles al estado limpio de demo
        var pedidosSemilla = await db.Pedidos
            .Include(p => p.Detalles)
            .Where(p => p.Id <= MaxPedidoSemillaId)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var pedidosRestaurados = new List<object>();

        foreach (var pedido in pedidosSemilla)
        {
            pedido.Activo = true;
            pedido.ConfirmadoPorId = null;
            pedido.ConfirmadoEn = null;
            pedido.PickingResultado = null;
            pedido.PickingEn = null;
            pedido.ComprobanteEstado = "SinComprobante";
            pedido.ComprobanteUrl = null;
            pedido.AuditadoPorId = null;
            pedido.AuditadoEn = null;
            pedido.LatitudEntrega = null;
            pedido.LongitudEntrega = null;
            pedido.FechaEnPuerta = null;
            pedido.EntregadoEn = null;
            pedido.EntregaFotoUrl = null;
            pedido.EntregaFirmaUrl = null;
            pedido.CancelacionSolicitadaPorId = null;
            pedido.CancelacionMotivo = null;
            pedido.CancelacionEstado = "Ninguna";
            pedido.ValidacionFallida = false;
            pedido.ValidacionDetalle = null;

            switch (pedido.Id)
            {
                case 1:
                    pedido.ClienteId = 1;
                    pedido.Estado = EstadoPedido.Entregado;
                    pedido.ChoferId = 3;
                    pedido.Observaciones = "Entregar en depósito trasero";
                    break;
                case 2:
                    pedido.ClienteId = 2;
                    pedido.Estado = EstadoPedido.Despachado;
                    pedido.ChoferId = 3;
                    pedido.Observaciones = null;
                    break;
                case 3:
                    pedido.ClienteId = 1;
                    pedido.Estado = EstadoPedido.Confirmado;
                    pedido.ChoferId = null;
                    pedido.Observaciones = "Urgente, requiere factura A";
                    break;
                case 4:
                    pedido.ClienteId = 3;
                    pedido.Estado = EstadoPedido.Confirmado;
                    pedido.ChoferId = null;
                    pedido.Observaciones = null;
                    break;
                case 5:
                    pedido.ClienteId = 1;
                    pedido.Estado = EstadoPedido.Pendiente;
                    pedido.ChoferId = null;
                    pedido.Observaciones = null;
                    break;
            }

            foreach (var detalle in pedido.Detalles)
            {
                if (detalle.CantidadPedida <= 0)
                    detalle.CantidadPedida = Math.Max(1, detalle.Cantidad);

                detalle.Cantidad = detalle.CantidadPedida;
                detalle.CantidadPreparada = detalle.CantidadPedida;
                detalle.CantidadEntregada = null;
                detalle.CantidadRechazada = null;
                detalle.MotivoRechazo = null;
            }

            pedidosRestaurados.Add(new
            {
                id = pedido.Id,
                numero = pedido.Numero,
                estado = pedido.Estado.ToString(),
                cliente_id = pedido.ClienteId,
                chofer_id = pedido.ChoferId
            });
        }

        await db.SaveChangesAsync(ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        // 7. Reiniciar secuencias AUTO_INCREMENT en MySQL para que el próximo pedido sea PED-000006
        if (usaTransaccion)
        {
            string[] sqlAutoIncrement =
            [
                "ALTER TABLE pedidos AUTO_INCREMENT = 6;",
                "ALTER TABLE detalles_pedido AUTO_INCREMENT = 11;",
                "ALTER TABLE productos AUTO_INCREMENT = 7;",
                "ALTER TABLE clientes AUTO_INCREMENT = 4;",
                "ALTER TABLE usuarios AUTO_INCREMENT = 6;",
                "ALTER TABLE notificaciones AUTO_INCREMENT = 1;",
                "ALTER TABLE cobros_pedido AUTO_INCREMENT = 1;",
                "ALTER TABLE intentos_entrega AUTO_INCREMENT = 1;",
                "ALTER TABLE pagos_cuenta_corriente AUTO_INCREMENT = 1;"
            ];

            foreach (var sql in sqlAutoIncrement)
            {
                await db.Database.ExecuteSqlRawAsync(sql, ct);
            }
        }

        // 8. Limpiar caché en memoria del backend (ej. caché de roles/usuarios en JWT)
        if (cache is MemoryCache memoryCache)
            memoryCache.Compact(1.0);

        return Ok(new
        {
            mensaje = "Base de datos y caché del backend restablecidos al estado limpio de demo.",
            eliminados = new
            {
                notificaciones = notificaciones.Count,
                operaciones_procesadas = operaciones.Count,
                cobros = cobros.Count,
                intentos_entrega = intentos.Count,
                pagos_cuenta_corriente = pagosCc.Count,
                pedidos_extra = pedidosExtra.Count,
                productos_extra = productosExtra.Count,
                clientes_extra = clientesExtra.Count,
                usuarios_extra = usuariosExtraIds.Count
            },
            productos_actualizados = productosSemilla.Count,
            pedidos_restaurados = pedidosRestaurados
        });
    }
}
