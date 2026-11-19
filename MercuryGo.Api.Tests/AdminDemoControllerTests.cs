using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MercuryGo.Api.Auth;
using MercuryGo.Api.Controllers;
using MercuryGo.Api.Data;
using MercuryGo.Api.Domain.Entities;
using Xunit;

namespace MercuryGo.Api.Tests;

public class AdminDemoControllerTests
{
    private static MercuryGoDbContext CrearContextoEnMemoria(string dbName)
    {
        var options = new DbContextOptionsBuilder<MercuryGoDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new MercuryGoDbContext(options);
    }

    [Fact]
    public void Controller_ExigeRolAdmin()
    {
        var authorize = typeof(AdminDemoController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);
        Assert.Equal(RolCodigos.Admin, authorize!.Roles);
    }

    [Fact]
    public async Task ResetDemo_LimpiaDatosAcumuladosYRestauraSemilla()
    {
        await using var db = CrearContextoEnMemoria(nameof(ResetDemo_LimpiaDatosAcumuladosYRestauraSemilla));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        cache.Set("auth:usuario:1", "cached-value");

        db.Productos.AddRange(
            new Producto { Id = 1, CategoriaId = 1, Nombre = "Aceite", Precio = 2400m, StockActual = 0, Disponible = false, Activo = false },
            new Producto { Id = 2, CategoriaId = 2, Nombre = "Harina", Precio = 950m, StockActual = 5, Disponible = true, Activo = true },
            new Producto { Id = 7, CategoriaId = 1, Nombre = "Producto Prueba Extra", Precio = 100m, StockActual = 10, Disponible = true, Activo = true }
        );

        db.Clientes.AddRange(
            new Cliente { Id = 1, RazonSocial = "Cliente 1", Cuit = "30-11111111-1", Activo = true },
            new Cliente { Id = 4, RazonSocial = "Cliente Extra", Cuit = "30-99999999-9", Activo = true }
        );

        db.Usuarios.AddRange(
            new Usuario { Id = 1, RolId = 1, Nombre = "Admin", Email = "admin@test.local", PasswordHash = "h", Activo = true },
            new Usuario { Id = 4, RolId = 4, ClienteId = 1, Nombre = "Cliente", Email = "cli@test.local", PasswordHash = "h", Activo = false },
            new Usuario { Id = 6, RolId = 4, Nombre = "Usuario Extra", Email = "extra@test.local", PasswordHash = "h", Activo = true }
        );

        db.Pedidos.AddRange(
            new Pedido { Id = 1, ClienteId = 1, Numero = "PED-000001", Estado = EstadoPedido.Cancelado, ChoferId = null, ComprobanteEstado = "Rechazado", Activo = false },
            new Pedido { Id = 2, ClienteId = 2, Numero = "PED-000002", Estado = EstadoPedido.Entregado, ChoferId = null, LatitudEntrega = -33.3, Activo = false },
            new Pedido { Id = 3, ClienteId = 1, Numero = "PED-000003", Estado = EstadoPedido.Despachado, ChoferId = 3, PickingResultado = "Incompleto", Activo = true },
            new Pedido { Id = 5, ClienteId = 2, Numero = "PED-000005", Estado = EstadoPedido.Cancelado, ChoferId = 3, Activo = true },
            new Pedido { Id = 99, ClienteId = 1, Numero = "PED-000099", Estado = EstadoPedido.Pendiente, Activo = true }
        );

        db.DetallesPedido.AddRange(
            new DetallePedido { Id = 1, PedidoId = 2, ProductoId = 2, Cantidad = 10, CantidadPedida = 20, CantidadPreparada = 10, CantidadRechazada = 10, MotivoRechazo = "Roto", PrecioUnitario = 950m },
            new DetallePedido { Id = 99, PedidoId = 99, ProductoId = 1, Cantidad = 2, CantidadPedida = 2, CantidadPreparada = 2, PrecioUnitario = 2400m }
        );

        db.Notificaciones.Add(new Notificacion { Id = 1, UsuarioId = 1, Titulo = "Picking viejo", Mensaje = "Aviso viejo", Leida = false });
        db.OperacionesProcesadas.Add(new OperacionProcesada { Id = "key-1", Tipo = "crear_pedido", UsuarioId = 1, ResultadoJson = "{}" });
        db.CobrosPedido.Add(new CobroPedido { Id = 1, PedidoId = 2, RegistradoPorId = 3, Monto = 500m, Metodo = "Efectivo", OcurridoEn = DateTime.UtcNow, RecibidoEn = DateTime.UtcNow });
        db.DispositivosPush.AddRange(
            new DispositivoPush { Id = 1, UsuarioId = 1, Token = "token-admin-keep" },
            new DispositivoPush { Id = 2, UsuarioId = 6, Token = "token-extra-delete" }
        );

        await db.SaveChangesAsync();

        var controller = new AdminDemoController(db, cache);
        var result = await controller.ResetDemo(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(200, ok.StatusCode);

        // Limpieza de acumulados
        Assert.Empty(await db.Notificaciones.ToListAsync());
        Assert.Empty(await db.OperacionesProcesadas.ToListAsync());
        Assert.Empty(await db.CobrosPedido.ToListAsync());
        Assert.Null(await db.Pedidos.FindAsync(99L));
        Assert.Null(await db.Productos.FindAsync(7L));
        Assert.Null(await db.Clientes.FindAsync(4L));
        Assert.Null(await db.Usuarios.FindAsync(6L));

        // Dispositivo push del usuario semilla conservado; el del usuario extra eliminado
        Assert.Single(await db.DispositivosPush.ToListAsync());
        Assert.NotNull(await db.DispositivosPush.FindAsync(1L));

        // Caché en memoria limpiado
        Assert.False(cache.TryGetValue("auth:usuario:1", out _));

        // Productos semilla restaurados
        var p1 = await db.Productos.FindAsync(1L);
        var p2 = await db.Productos.FindAsync(2L);
        Assert.Equal(150, p1!.StockActual);
        Assert.True(p1.Disponible);
        Assert.True(p1.Activo);
        Assert.Equal(150, p2!.StockActual);

        // Pedidos semilla restaurados
        var ped1 = await db.Pedidos.FindAsync(1L);
        var ped2 = await db.Pedidos.FindAsync(2L);
        var ped3 = await db.Pedidos.FindAsync(3L);
        var ped5 = await db.Pedidos.FindAsync(5L);

        Assert.Equal(EstadoPedido.Entregado, ped1!.Estado);
        Assert.Equal("SinComprobante", ped1.ComprobanteEstado);

        Assert.Equal(EstadoPedido.Despachado, ped2!.Estado);
        Assert.Equal(3L, ped2.ChoferId);
        Assert.Null(ped2.LatitudEntrega);
        Assert.True(ped2.Activo);

        var det2 = await db.DetallesPedido.FindAsync(1L);
        Assert.Equal(20, det2!.Cantidad);
        Assert.Equal(20, det2.CantidadPreparada);
        Assert.Null(det2.CantidadRechazada);

        Assert.Equal(EstadoPedido.Confirmado, ped3!.Estado);
        Assert.Null(ped3.ChoferId);
        Assert.Null(ped3.PickingResultado);

        Assert.Equal(EstadoPedido.Pendiente, ped5!.Estado);
        Assert.Equal(1L, ped5.ClienteId);
        Assert.Null(ped5.ChoferId);
    }
}
