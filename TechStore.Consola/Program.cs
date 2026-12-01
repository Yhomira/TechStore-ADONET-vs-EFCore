using TechStore.Ado;
using TechStore.Core;
using TechStore.Ef;

const string CadenaAdo = "Server=.;Database=TechStoreDB;Trusted_Connection=True;TrustServerCertificate=True;";
string cadenaEf = ConexionEf.Cadena;

IProductoRepositorio productos = new ProductoRepositorioAdo(CadenaAdo);
IVentaRepositorio ventas = new VentaRepositorioAdo(CadenaAdo);
string tecnologia = "ADO.NET";
bool salir = false;

while (!salir)
{
    Console.WriteLine($"\n===== TECHSTORE | Tecnología actual: {tecnologia} =====");
    Console.WriteLine("1. Cambiar tecnología (ADO.NET / EF Core)");
    Console.WriteLine("2. Buscar productos");
    Console.WriteLine("3. Registrar venta exitosa");
    Console.WriteLine("4. Venta con Rollback (sin stock)");
    Console.WriteLine("5. Reporte de ventas por categoría");
    Console.WriteLine("6. Pruebas de rendimiento");
    Console.WriteLine("0. Salir");
    Console.Write("Opción: ");
    try
    {
        switch (Console.ReadLine())
        {
            case "1": CambiarTecnologia(); break;
            case "2": Buscar(); break;
            case "3": VentaExitosa(); break;
            case "4": VentaConRollback(); break;
            case "5": Reporte(); break;
            // case "6": Rendimiento.Ejecutar(CadenaAdo, cadenaEf); break;   // se activa en el Paso 8
            case "0": salir = true; break;
            default: Console.WriteLine("Opción no válida."); break;
        }
    }
    catch (Exception ex) { Console.WriteLine("Error: " + ex.Message); }
}

void CambiarTecnologia()
{
    if (tecnologia == "ADO.NET")
    {
        productos = new ProductoRepositorioEf(cadenaEf);
        ventas = new VentaRepositorioEf(cadenaEf);
        tecnologia = "EF Core";
    }
    else
    {
        productos = new ProductoRepositorioAdo(CadenaAdo);
        ventas = new VentaRepositorioAdo(CadenaAdo);
        tecnologia = "ADO.NET";
    }
}

void Buscar()
{
    Console.Write("Texto a buscar: ");
    var texto = Console.ReadLine() ?? "";
    Console.Write("Id de categoría (Enter = todas): ");
    int? idCat = int.TryParse(Console.ReadLine(), out var n) ? n : null;
    var r = productos.Buscar(texto, idCat);
    Console.WriteLine($"{r.Count} resultados. Primeros 5:");
    foreach (var p in r.Take(5))
        Console.WriteLine($"{p.IdProducto} | {p.Codigo} | {p.Nombre} | RD${p.Precio:N2} | Stock {p.Stock}");
}

void VentaExitosa()
{
    var id = ventas.RegistrarVenta(1, new List<(int IdProducto, int Cantidad)> { (1, 1), (2, 1) });
    Console.WriteLine($"Venta registrada con Id {id}.");
}

void VentaConRollback()
{
    var antes = productos.ObtenerPorId(1)!;
    Console.WriteLine($"Stock del producto 1 ANTES: {antes.Stock}");
    try
    {
        ventas.RegistrarVenta(1, new List<(int IdProducto, int Cantidad)> { (1, 1), (2, 999999) });
    }
    catch (InvalidOperationException ex)
    {
        Console.WriteLine("ROLLBACK: " + ex.Message);
    }
    var despues = productos.ObtenerPorId(1)!;
    Console.WriteLine($"Stock del producto 1 DESPUÉS: {despues.Stock} (debe ser igual al de antes)");
}

void Reporte()
{
    var rep = productos.ReporteVentasPorCategoria(DateTime.Today.AddYears(-1), DateTime.Now);
    Console.WriteLine($"{"Categoría",-14}{"Unidades",10}{"Total vendido",20}");
    foreach (var r in rep)
        Console.WriteLine($"{r.Categoria,-14}{r.UnidadesVendidas,10}{r.TotalVendido,20:N2}");
}