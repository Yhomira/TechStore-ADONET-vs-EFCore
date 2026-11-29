namespace TechStore.Core;

public interface IProductoRepositorio
{
    List<Producto> ObtenerTodos();
    List<Producto> ObtenerPrimeros(int cantidad);   // extra
    Producto? ObtenerPorId(int id);
    List<Producto> Buscar(string texto, int? idCategoria);
    int Agregar(Producto producto);
    int AgregarVarios(List<Producto> productos);    // extra
    bool Actualizar(Producto producto);
    bool Eliminar(int id);
    int AjustarPrecios(int idCategoria, decimal porcentaje);
    List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta);
}

public interface IVentaRepositorio
{
    int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items);
}