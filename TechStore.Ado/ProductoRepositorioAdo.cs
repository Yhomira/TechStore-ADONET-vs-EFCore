using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.Ado;

public class ProductoRepositorioAdo : IProductoRepositorio
{
    private readonly string _cadena;
    public ProductoRepositorioAdo(string cadena) => _cadena = cadena;

    private const string Columnas = "IdProducto, Codigo, Nombre, Precio, Stock, IdCategoria, Marca";

    private static Producto Mapear(SqlDataReader r) => new Producto
    {
        IdProducto = r.GetInt32(0),
        Codigo = r.GetString(1),
        Nombre = r.GetString(2),
        Precio = r.GetDecimal(3),
        Stock = r.GetInt32(4),
        IdCategoria = r.GetInt32(5),
        Marca = r.IsDBNull(6) ? null : r.GetString(6)
    };

    private static List<Producto> Leer(SqlCommand cmd)
    {
        var lista = new List<Producto>();
        using var lector = cmd.ExecuteReader();
        while (lector.Read()) lista.Add(Mapear(lector));
        return lista;
    }

    public List<Producto> ObtenerTodos()
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand("SELECT " + Columnas + " FROM Producto", con);
        return Leer(cmd);
    }

    public List<Producto> ObtenerPrimeros(int cantidad)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand("SELECT TOP (@n) " + Columnas + " FROM Producto ORDER BY IdProducto", con);
        cmd.Parameters.AddWithValue("@n", cantidad);
        return Leer(cmd);
    }

    public Producto? ObtenerPorId(int id)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand("SELECT " + Columnas + " FROM Producto WHERE IdProducto = @id", con);
        cmd.Parameters.AddWithValue("@id", id);
        return Leer(cmd).FirstOrDefault();
    }

    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        var sql = new StringBuilder("SELECT " + Columnas + " FROM Producto WHERE Nombre LIKE @texto");
        if (idCategoria.HasValue) sql.Append(" AND IdCategoria = @idCategoria");

        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand(sql.ToString(), con);
        cmd.Parameters.Add("@texto", SqlDbType.NVarChar, 100).Value = "%" + texto + "%";
        if (idCategoria.HasValue)
            cmd.Parameters.Add("@idCategoria", SqlDbType.Int).Value = idCategoria.Value;
        return Leer(cmd);
    }

    public int Agregar(Producto p)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand(
            "INSERT INTO Producto (Codigo, Nombre, Precio, Stock, IdCategoria, Marca) " +
            "VALUES (@codigo, @nombre, @precio, @stock, @idCategoria, @marca); " +
            "SELECT CAST(SCOPE_IDENTITY() AS INT);", con);
        cmd.Parameters.AddWithValue("@codigo", p.Codigo);
        cmd.Parameters.AddWithValue("@nombre", p.Nombre);
        cmd.Parameters.Add(Prm.Dec("@precio", p.Precio));
        cmd.Parameters.AddWithValue("@stock", p.Stock);
        cmd.Parameters.AddWithValue("@idCategoria", p.IdCategoria);
        cmd.Parameters.AddWithValue("@marca", (object?)p.Marca ?? DBNull.Value);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public int AgregarVarios(List<Producto> productos)
    {
        var tabla = new DataTable();
        tabla.Columns.Add("Codigo", typeof(string));
        tabla.Columns.Add("Nombre", typeof(string));
        tabla.Columns.Add("Precio", typeof(decimal));
        tabla.Columns.Add("Stock", typeof(int));
        tabla.Columns.Add("IdCategoria", typeof(int));
        tabla.Columns.Add("Marca", typeof(string));
        foreach (var p in productos)
            tabla.Rows.Add(p.Codigo, p.Nombre, p.Precio, p.Stock, p.IdCategoria, p.Marca);

        using var con = new SqlConnection(_cadena);
        con.Open();
        using var bulk = new SqlBulkCopy(con) { DestinationTableName = "Producto" };
        foreach (DataColumn c in tabla.Columns) bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);
        bulk.WriteToServer(tabla);
        return productos.Count;
    }

    public bool Actualizar(Producto p)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand(
            "UPDATE Producto SET Codigo = @codigo, Nombre = @nombre, Precio = @precio, " +
            "Stock = @stock, IdCategoria = @idCategoria, Marca = @marca WHERE IdProducto = @id", con);
        cmd.Parameters.AddWithValue("@codigo", p.Codigo);
        cmd.Parameters.AddWithValue("@nombre", p.Nombre);
        cmd.Parameters.Add(Prm.Dec("@precio", p.Precio));
        cmd.Parameters.AddWithValue("@stock", p.Stock);
        cmd.Parameters.AddWithValue("@idCategoria", p.IdCategoria);
        cmd.Parameters.AddWithValue("@marca", (object?)p.Marca ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", p.IdProducto);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Eliminar(int id)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using (var chk = new SqlCommand("SELECT COUNT(*) FROM DetalleVenta WHERE IdProducto = @id", con))
        {
            chk.Parameters.AddWithValue("@id", id);
            if (Convert.ToInt32(chk.ExecuteScalar()) > 0)
            {
                Console.WriteLine($"No se puede eliminar el producto {id}: tiene ventas registradas.");
                return false;
            }
        }
        try
        {
            using var cmd = new SqlCommand("DELETE FROM Producto WHERE IdProducto = @id", con);
            cmd.Parameters.AddWithValue("@id", id);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: está referenciado por otros datos.");
            return false;
        }
    }

    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand(
            "UPDATE Producto SET Precio = ROUND(Precio * (1 + @porcentaje / 100.0), 2) " +
            "WHERE IdCategoria = @idCategoria", con);
        cmd.Parameters.Add(Prm.Dec("@porcentaje", porcentaje));
        cmd.Parameters.AddWithValue("@idCategoria", idCategoria);
        return cmd.ExecuteNonQuery();
    }

    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        const string sql =
            "SELECT c.Nombre, SUM(d.Cantidad) AS Unidades, SUM(d.Cantidad * d.PrecioUnitario) AS Total " +
            "FROM DetalleVenta d " +
            "JOIN Venta v ON v.IdVenta = d.IdVenta " +
            "JOIN Producto p ON p.IdProducto = d.IdProducto " +
            "JOIN Categoria c ON c.IdCategoria = p.IdCategoria " +
            "WHERE v.Fecha >= @desde AND v.Fecha <= @hasta " +
            "GROUP BY c.Nombre ORDER BY c.Nombre";

        var lista = new List<ReporteCategoria>();
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@desde", SqlDbType.DateTime).Value = desde;
        cmd.Parameters.Add("@hasta", SqlDbType.DateTime).Value = hasta;
        using var r = cmd.ExecuteReader();
        while (r.Read())
            lista.Add(new ReporteCategoria
            {
                Categoria = r.GetString(0),
                UnidadesVendidas = r.GetInt32(1),
                TotalVendido = r.GetDecimal(2)
            });
        return lista;
    }
}