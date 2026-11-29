using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.Ado;

public class VentaRepositorioAdo : IVentaRepositorio
{
    private readonly string _cadena;
    public VentaRepositorioAdo(string cadena) => _cadena = cadena;

    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        using var con = new SqlConnection(_cadena);
        con.Open();
        using var tx = con.BeginTransaction();
        try
        {
            int idVenta;
            using (var cmd = new SqlCommand(
                "INSERT INTO Venta (IdCliente, Total) VALUES (@idCliente, 0); " +
                "SELECT CAST(SCOPE_IDENTITY() AS INT);", con, tx))
            {
                cmd.Parameters.AddWithValue("@idCliente", idCliente);
                idVenta = Convert.ToInt32(cmd.ExecuteScalar());
            }

            decimal total = 0;
            foreach (var (idProducto, cantidad) in items)
            {
                decimal precio;
                int stock;
                using (var cmd = new SqlCommand(
                    "SELECT Precio, Stock FROM Producto WITH (UPDLOCK, ROWLOCK) WHERE IdProducto = @id", con, tx))
                {
                    cmd.Parameters.AddWithValue("@id", idProducto);
                    using var r = cmd.ExecuteReader();
                    if (!r.Read())
                        throw new InvalidOperationException($"El producto {idProducto} no existe.");
                    precio = r.GetDecimal(0);
                    stock = r.GetInt32(1);
                }

                if (stock < cantidad)
                    throw new InvalidOperationException(
                        $"Stock insuficiente para el producto {idProducto} (disponible: {stock}, solicitado: {cantidad}).");

                using (var cmd = new SqlCommand(
                    "INSERT INTO DetalleVenta (IdVenta, IdProducto, Cantidad, PrecioUnitario) " +
                    "VALUES (@v, @p, @c, @pu)", con, tx))
                {
                    cmd.Parameters.AddWithValue("@v", idVenta);
                    cmd.Parameters.AddWithValue("@p", idProducto);
                    cmd.Parameters.AddWithValue("@c", cantidad);
                    cmd.Parameters.Add(Prm.Dec("@pu", precio));
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand(
                    "UPDATE Producto SET Stock = Stock - @c WHERE IdProducto = @p", con, tx))
                {
                    cmd.Parameters.AddWithValue("@c", cantidad);
                    cmd.Parameters.AddWithValue("@p", idProducto);
                    cmd.ExecuteNonQuery();
                }
                total += precio * cantidad;
            }

            using (var cmd = new SqlCommand("UPDATE Venta SET Total = @t WHERE IdVenta = @v", con, tx))
            {
                cmd.Parameters.Add(Prm.Dec("@t", total, 12, 2));
                cmd.Parameters.AddWithValue("@v", idVenta);
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
            return idVenta;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}