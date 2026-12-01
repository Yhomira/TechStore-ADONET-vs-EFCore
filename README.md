# TechStore: ADO.NET vs Entity Framework Core

Evaluación comparativa práctica. Se implementa el mismo módulo de inventario y ventas con ADO.NET y con EF Core, ambos detrás de las mismas interfaces (`IProductoRepositorio`, `IVentaRepositorio`), y se miden rendimiento y esfuerzo de desarrollo.

## Requisitos
- Windows con Visual Studio 2022
- .NET 9 SDK
- SQL Server 2022 (instancia local por defecto, `Server=.`)
- SQL Server Management Studio (SSMS)

## Estructura
| Proyecto | Contenido |
|---|---|
| `TechStore.Core` | Modelos e interfaces comunes |
| `TechStore.Ado` | Repositorios con ADO.NET (Microsoft.Data.SqlClient) |
| `TechStore.Ef` | Contexto, repositorios y migraciones de EF Core (Code First) |
| `TechStore.DbFirst` | Modelo generado con `Scaffold-DbContext` (Database First) |
| `TechStore.Consola` | Menú y pruebas de rendimiento |
| `RESULTADOS/` | CSV con los resultados de rendimiento |

## Cómo ejecutarlo

1. **Base de datos ADO.NET.** En SSMS abre y ejecuta `TechStoreDB.sql`. Crea `TechStoreDB` con restricciones y 50,000 productos, 5 categorías, 100 clientes y 1,000 ventas.
2. **Cadenas de conexión.** Si tu instancia no es la predeterminada (por ejemplo `.\SQLEXPRESS`), cambia `Server=.` en `TechStore.Consola/Program.cs` (`CadenaAdo`) y en `TechStore.Ef/TechStoreContext.cs` (`ConexionEf.Cadena`).
3. **Base de datos EF Core.** Abre `TechStore.Core/TechStore.Core.sln`. En la Consola del administrador de paquetes ejecuta:
   ```
   Update-Database -Project TechStore.Ef -StartupProject TechStore.Consola
   ```
   Esto crea `TechStoreDB_EF` con las migraciones `Inicial` y `AgregarMarca`.
4. **Datos de EF.** En SSMS ejecuta `CargarDatosEF.sql` para copiar los mismos datos a `TechStoreDB_EF`.
5. **Ejecutar.** Pon `TechStore.Consola` como proyecto de inicio. Para las pruebas de rendimiento compila en **Release** y ejecuta sin depurar (Ctrl + F5), luego elige la opción 6.
6. **Database First.** Pon `TechStore.DbFirst` como proyecto de inicio y ejecútalo: consulta `TechStoreDB` con el modelo generado.

## Menú de la consola
1. Cambiar tecnología (ADO.NET / EF Core)
2. Buscar productos
3. Registrar venta exitosa
4. Venta con Rollback (sin stock)
5. Reporte de ventas por categoría
6. Pruebas de rendimiento

## Equipo de pruebas
AMD Ryzen 7 8840U, 16 GB RAM, SQL Server 2022, .NET 9.0, EF Core 9.0.0.