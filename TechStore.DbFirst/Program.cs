using TechStore.DbFirst.Models;

using var db = new TechStoreDbContext();

var total = db.Productos.Count();
Console.WriteLine($"Productos en TechStoreDB: {total}");

var caros = db.Productos
    .OrderByDescending(p => p.Precio)
    .Take(5)
    .Select(p => new { p.Codigo, p.Nombre, p.Precio })
    .ToList();

Console.WriteLine("Los 5 productos más caros:");
foreach (var p in caros)
    Console.WriteLine($"{p.Codigo} | {p.Nombre} | RD${p.Precio:N2}");