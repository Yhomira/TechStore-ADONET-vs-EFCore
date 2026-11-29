using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.Ef;

public class VentaRepositorioEf : IVentaRepositorio
{
    private readonly DbContextOptions<TechStoreContext> _opciones;

    public VentaRepositorioEf(string cadena)
        => _opciones = new DbContextOptionsBuilder<TechStoreContext>().UseSqlServer(cadena).Options;

    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        using var db = new TechStoreContext(_opciones);
        using var tx = db.Database.BeginTransaction();
        try
        {
            var venta = new Venta { IdCliente = idCliente };
            decimal total = 0;
            foreach (var (idProducto, cantidad) in items)
            {
                var producto = db.Productos.Find(idProducto)
                    ?? throw new InvalidOperationException($"El producto {idProducto} no existe.");
                if (producto.Stock < cantidad)
                    throw new InvalidOperationException(
                        $"Stock insuficiente para el producto {idProducto} (disponible: {producto.Stock}, solicitado: {cantidad}).");
                producto.Stock -= cantidad;
                venta.Detalles.Add(new DetalleVenta
                {
                    IdProducto = idProducto,
                    Cantidad = cantidad,
                    PrecioUnitario = producto.Precio
                });
                total += producto.Precio * cantidad;
            }
            venta.Total = total;
            db.Ventas.Add(venta);
            db.SaveChanges();
            tx.Commit();
            return venta.IdVenta;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}