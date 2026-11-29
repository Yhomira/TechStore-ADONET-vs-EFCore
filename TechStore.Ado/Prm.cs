using System.Data;
using Microsoft.Data.SqlClient;

namespace TechStore.Ado;

internal static class Prm
{
    public static SqlParameter Dec(string nombre, decimal valor, byte precision = 10, byte escala = 2)
        => new SqlParameter(nombre, SqlDbType.Decimal) { Precision = precision, Scale = escala, Value = valor };
}