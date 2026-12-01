using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.SqlClient;
using TechStore.Ado;
using TechStore.Core;
using TechStore.Ef;

public static class Rendimiento
{
    private record Fila(string Escenario, double? Ado, double? Ef);

    private static readonly List<Fila> filas = new();
    private static readonly Random rnd = new(42);   // semilla fija: mismas pruebas para ambas tecnologías

    // Regla de la práctica: 5 repeticiones, se descarta la primera y se promedia
    private static double Medir(Action accion, int repeticiones = 5)
    {
        var tiempos = new List<double>();
        for (int i = 0; i < repeticiones; i++)
        {
            var reloj = Stopwatch.StartNew();
            accion();
            reloj.Stop();
            if (i > 0) tiempos.Add(reloj.Elapsed.TotalMilliseconds);
        }
        return tiempos.Average();
    }

    private static void Sql(string cadena, string sql)
    {
        using var cn = new SqlConnection(cadena);
        cn.Open();
        using var cmd = new SqlCommand(sql, cn) { CommandTimeout = 300 };
        cmd.ExecuteNonQuery();
    }

    private static int Escalar(string cadena, string sql)
    {
        using var cn = new SqlConnection(cadena);
        cn.Open();
        using var cmd = new SqlCommand(sql, cn);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static List<Producto> Generar(int n)
        => Enumerable.Range(0, n).Select(_ => new Producto
        {
            Codigo = "ZZ" + Guid.NewGuid().ToString("N")[..18],   // 20 caracteres, único
            Nombre = "Producto Perf",
            Precio = 100m,
            Stock = 10,
            IdCategoria = 1
        }).ToList();

    public static void Ejecutar(string cadAdo, string cadEf)
    {
        filas.Clear();
        var pAdo = new ProductoRepositorioAdo(cadAdo);
        var pEf = new ProductoRepositorioEf(cadEf);
        var pEfNt = new ProductoRepositorioEf(cadEf, true);   // AsNoTracking
        var vAdo = new VentaRepositorioAdo(cadAdo);
        var vEf = new VentaRepositorioEf(cadEf);

        Console.WriteLine("\nEjecutando pruebas (puede tardar varios minutos, no cierres la ventana)...\n");

        // 1. Leer todos: 1,000 / 10,000 / 50,000
        Console.WriteLine("Escenario 1: leer productos...");
        foreach (var n in new[] { 1000, 10000, 50000 })
        {
            double a = Medir(() => pAdo.ObtenerPrimeros(n));
            double e = Medir(() => pEf.ObtenerPrimeros(n));
            double en = Medir(() => pEfNt.ObtenerPrimeros(n));
            filas.Add(new($"1. Leer {n:N0} (EF con seguimiento)", a, e));
            filas.Add(new($"1. Leer {n:N0} (EF AsNoTracking)", a, en));
        }

        // 2. Buscar por Id: 1,000 búsquedas con ids aleatorios
        Console.WriteLine("Escenario 2: buscar por Id...");
        var ids = Enumerable.Range(0, 1000).Select(_ => rnd.Next(1, 50001)).ToArray();
        filas.Add(new("2. Buscar por Id (1,000 búsquedas)",
            Medir(() => { foreach (var id in ids) pAdo.ObtenerPorId(id); }),
            Medir(() => { foreach (var id in ids) pEf.ObtenerPorId(id); })));

        // 3. Buscar con filtros: texto + categoría, 100 veces
        Console.WriteLine("Escenario 3: buscar con filtros...");
        var cats = Enumerable.Range(0, 100).Select(_ => rnd.Next(1, 6)).ToArray();
        filas.Add(new("3. Buscar con filtros (100 veces)",
            Medir(() => { foreach (var c in cats) pAdo.Buscar("Producto 12", c); }),
            Medir(() => { foreach (var c in cats) pEf.Buscar("Producto 12", c); })));

        // 4. Insertar 1,000 uno a uno y en bloque
        Console.WriteLine("Escenario 4: insertar...");
        try
        {
            filas.Add(new("4. Insertar 1,000 uno a uno",
                Medir(() => { foreach (var p in Generar(1000)) pAdo.Agregar(p); }),
                Medir(() => { foreach (var p in Generar(1000)) pEf.Agregar(p); })));
            filas.Add(new("4. Insertar 1,000 en bloque",
                Medir(() => pAdo.AgregarVarios(Generar(1000))),
                Medir(() => pEf.AgregarVarios(Generar(1000)))));
        }
        finally
        {
            Sql(cadAdo, "DELETE FROM dbo.Producto WHERE Codigo LIKE 'ZZ%'");
            Sql(cadEf, "DELETE FROM dbo.Producto WHERE Codigo LIKE 'ZZ%'");
        }

        // 5. Actualización masiva (se respaldan los precios y se restauran al final)
        Console.WriteLine("Escenario 5: actualización masiva...");
        const string respaldoPrecio =
            "IF OBJECT_ID('dbo.PerfBackupPrecio') IS NOT NULL DROP TABLE dbo.PerfBackupPrecio; " +
            "SELECT IdProducto, Precio INTO dbo.PerfBackupPrecio FROM dbo.Producto WHERE IdCategoria = 1;";
        const string restaurarPrecio =
            "UPDATE p SET p.Precio = b.Precio FROM dbo.Producto p " +
            "JOIN dbo.PerfBackupPrecio b ON b.IdProducto = p.IdProducto; DROP TABLE dbo.PerfBackupPrecio;";
        Sql(cadAdo, respaldoPrecio);
        Sql(cadEf, respaldoPrecio);
        try
        {
            double a = Medir(() => pAdo.AjustarPrecios(1, 1m));
            double eEnt = Medir(() => pEf.AjustarPrecios(1, 1m));
            double eExec = Medir(() => pEf.AjustarPreciosExecuteUpdate(1, 1m));
            filas.Add(new("5. Ajustar precios (EF entidades)", a, eEnt));
            filas.Add(new("5. Ajustar precios (EF ExecuteUpdate)", a, eExec));
        }
        finally
        {
            Sql(cadAdo, restaurarPrecio);
            Sql(cadEf, restaurarPrecio);
        }

        // 6. Reporte
        Console.WriteLine("Escenario 6: reporte...");
        var desde = DateTime.Today.AddYears(-1);
        var hasta = DateTime.Now;
        filas.Add(new("6. Reporte ventas por categoría",
            Medir(() => pAdo.ReporteVentasPorCategoria(desde, hasta)),
            Medir(() => pEf.ReporteVentasPorCategoria(desde, hasta))));

        // 7. Venta transaccional: 100 ventas de 3 productos
        Console.WriteLine("Escenario 7: ventas transaccionales...");
        var ventas = Enumerable.Range(0, 100).Select(_ =>
            Enumerable.Range(1, 300).OrderBy(__ => rnd.Next()).Take(3)
                      .Select(id => (IdProducto: id, Cantidad: 1)).ToList()).ToList();

        const string respaldoStock =
            "IF OBJECT_ID('dbo.PerfBackupStock') IS NOT NULL DROP TABLE dbo.PerfBackupStock; " +
            "SELECT IdProducto, Stock INTO dbo.PerfBackupStock FROM dbo.Producto WHERE IdProducto <= 300; " +
            "UPDATE dbo.Producto SET Stock = 100000 WHERE IdProducto <= 300;";
        Sql(cadAdo, respaldoStock);
        Sql(cadEf, respaldoStock);
        int maxAdo = Escalar(cadAdo, "SELECT ISNULL(MAX(IdVenta),0) FROM dbo.Venta");
        int maxEf = Escalar(cadEf, "SELECT ISNULL(MAX(IdVenta),0) FROM dbo.Venta");
        try
        {
            filas.Add(new("7. Venta transaccional (100 ventas x 3)",
                Medir(() => { foreach (var v in ventas) vAdo.RegistrarVenta(1, v); }),
                Medir(() => { foreach (var v in ventas) vEf.RegistrarVenta(1, v); })));
        }
        finally
        {
            LimpiarVentas(cadAdo, maxAdo);
            LimpiarVentas(cadEf, maxEf);
        }

        Mostrar();
    }

    private static void LimpiarVentas(string cadena, int maxId)
        => Sql(cadena,
            $"DELETE FROM dbo.DetalleVenta WHERE IdVenta > {maxId}; " +
            $"DELETE FROM dbo.Venta WHERE IdVenta > {maxId}; " +
            "UPDATE p SET p.Stock = b.Stock FROM dbo.Producto p " +
            "JOIN dbo.PerfBackupStock b ON b.IdProducto = p.IdProducto; DROP TABLE dbo.PerfBackupStock;");

    private static void Mostrar()
    {
        Console.WriteLine();
        Console.WriteLine($"{"Escenario",-42}{"ADO.NET (ms)",14}{"EF Core (ms)",14}{"EF/ADO",9}");
        Console.WriteLine(new string('-', 79));
        var csv = new List<string> { "Escenario;ADO_ms;EF_ms;Relacion" };
        foreach (var f in filas)
        {
            double rel = f.Ef!.Value / f.Ado!.Value;
            Console.WriteLine($"{f.Escenario,-42}{f.Ado,14:N1}{f.Ef,14:N1}{rel,8:N2}x");
            csv.Add(string.Join(";", f.Escenario,
                f.Ado.Value.ToString("F2", CultureInfo.InvariantCulture),
                f.Ef.Value.ToString("F2", CultureInfo.InvariantCulture),
                rel.ToString("F2", CultureInfo.InvariantCulture)));
        }
        string ruta = Path.Combine(AppContext.BaseDirectory, "resultados_rendimiento.csv");
        File.WriteAllLines(ruta, csv);
        Console.WriteLine($"\nPromedio de 4 repeticiones (se descarta la primera). Resultados guardados en:\n{ruta}");
    }
}