using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.Ef;

public class ProductoRepositorioEf : IProductoRepositorio
{
    private readonly DbContextOptions<TechStoreContext> _opciones;
    private readonly bool _sinSeguimiento;

    public ProductoRepositorioEf(string cadena, bool sinSeguimiento = false)
    {
        _opciones = new DbContextOptionsBuilder<TechStoreContext>().UseSqlServer(cadena).Options;
        _sinSeguimiento = sinSeguimiento;
    }

    private TechStoreContext Crear() => new TechStoreContext(_opciones);

    private IQueryable<Producto> Consulta(TechStoreContext db)
        => _sinSeguimiento ? db.Productos.AsNoTracking() : db.Productos;

    public List<Producto> ObtenerTodos()
    {
        using var db = Crear();
        return Consulta(db).ToList();
    }

    public List<Producto> ObtenerPrimeros(int cantidad)
    {
        using var db = Crear();
        return Consulta(db).OrderBy(p => p.IdProducto).Take(cantidad).ToList();
    }

    public Producto? ObtenerPorId(int id)
    {
        using var db = Crear();
        return Consulta(db).FirstOrDefault(p => p.IdProducto == id);
    }

    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        using var db = Crear();
        var q = Consulta(db).Where(p => p.Nombre.Contains(texto));
        if (idCategoria.HasValue) q = q.Where(p => p.IdCategoria == idCategoria.Value);
        return q.ToList();
    }

    public int Agregar(Producto producto)
    {
        using var db = Crear();
        db.Productos.Add(producto);
        db.SaveChanges();
        return producto.IdProducto;
    }

    public int AgregarVarios(List<Producto> productos)
    {
        using var db = Crear();
        db.Productos.AddRange(productos);
        return db.SaveChanges();
    }

    public bool Actualizar(Producto producto)
    {
        using var db = Crear();
        var existente = db.Productos.Find(producto.IdProducto);
        if (existente == null) return false;
        db.Entry(existente).CurrentValues.SetValues(producto);
        db.SaveChanges();
        return true;
    }

    public bool Eliminar(int id)
    {
        using var db = Crear();
        if (db.Detalles.Any(d => d.IdProducto == id))
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: tiene ventas registradas.");
            return false;
        }
        var p = db.Productos.Find(id);
        if (p == null) return false;
        try
        {
            db.Productos.Remove(p);
            db.SaveChanges();
            return true;
        }
        catch (DbUpdateException)
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: está referenciado por otros datos.");
            return false;
        }
    }

    // Versión 1: carga y modifica las entidades
    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        using var db = Crear();
        var factor = 1 + porcentaje / 100m;
        var lista = db.Productos.Where(p => p.IdCategoria == idCategoria).ToList();
        foreach (var p in lista) p.Precio = Math.Round(p.Precio * factor, 2);
        return db.SaveChanges();
    }

    // Versión 2: un solo UPDATE en la base de datos
    public int AjustarPreciosExecuteUpdate(int idCategoria, decimal porcentaje)
    {
        using var db = Crear();
        var factor = 1 + porcentaje / 100m;
        return db.Productos.Where(p => p.IdCategoria == idCategoria)
                 .ExecuteUpdate(s => s.SetProperty(p => p.Precio, p => p.Precio * factor));
    }

    private static IQueryable<ReporteCategoria> ConsultaReporte(TechStoreContext db, DateTime desde, DateTime hasta)
        => db.Detalles
             .Where(d => d.Venta!.Fecha >= desde && d.Venta!.Fecha <= hasta)
             .GroupBy(d => d.Producto!.Categoria!.Nombre)
             .Select(g => new ReporteCategoria
             {
                 Categoria = g.Key,
                 UnidadesVendidas = g.Sum(d => d.Cantidad),
                 TotalVendido = g.Sum(d => d.Cantidad * d.PrecioUnitario)
             })
             .OrderBy(r => r.Categoria);

    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        using var db = Crear();
        return ConsultaReporte(db, desde, hasta).ToList();
    }

    // Para el informe: muestra el SQL que genera EF
    public string SqlDelReporte(DateTime desde, DateTime hasta)
    {
        using var db = Crear();
        return ConsultaReporte(db, desde, hasta).ToQueryString();
    }
}