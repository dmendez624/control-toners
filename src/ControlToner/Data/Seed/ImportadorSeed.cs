using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ControlToner.Services;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Data.Seed;

/// <summary>
/// Importación inicial re-ejecutable: BORRA todos los datos y los recarga desde seed.json.
/// Uso: dotnet run -- --importar [--si]
/// </summary>
public static class ImportadorSeed
{
    public sealed record SeedToner(string Codigo, string Modelo, string Marca, ColorToner Color, TipoSuministro Tipo,
        string Nombre, string Impresoras, string DescripcionPedido, int StockMinimo, int StockObjetivo);

    public sealed record SeedAgencia(string Nombre, string? Region);

    public sealed record SeedMovimiento(DateOnly Fecha, TipoMovimiento Tipo, string Codigo, int Cantidad, string Agencia,
        string? Referencia, string? Observacion, string? Origen);

    public sealed record SeedDetalleConteo(string Codigo, int? Cantidad, bool Provisional, bool Pendiente, string? Nota);

    public sealed record SeedConteo(DateOnly Fecha, string? Observacion, List<SeedDetalleConteo> Detalles);

    public sealed record SeedDatos(List<SeedToner> Toners, List<SeedAgencia> Agencias, List<SeedMovimiento> Movimientos, SeedConteo Conteo);

    private const string ReiniciarIdentidades = """
        DECLARE @t sysname, @sql nvarchar(400);
        DECLARE c CURSOR LOCAL FAST_FORWARD FOR
            SELECT OBJECT_NAME(object_id) FROM sys.identity_columns
            WHERE OBJECT_NAME(object_id) IN ('Movimiento','ConteoDetalle','ConteoFisico','Toner','Agencia')
              AND last_value IS NOT NULL;
        OPEN c; FETCH NEXT FROM c INTO @t;
        WHILE @@FETCH_STATUS = 0
        BEGIN
            SET @sql = N'DBCC CHECKIDENT (' + QUOTENAME(@t, '''') + N', RESEED, 0) WITH NO_INFOMSGS';
            EXEC (@sql);
            FETCH NEXT FROM c INTO @t;
        END
        CLOSE c; DEALLOCATE c;
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<int> EjecutarAsync(IDbContextFactory<AppDbContext> dbf, string rutaSeed, bool confirmado)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { /* sin consola (p. ej. pruebas) */ }
        if (!File.Exists(rutaSeed))
        {
            Console.Error.WriteLine($"No se encontró el archivo de datos: {rutaSeed}");
            return 1;
        }

        var datos = JsonSerializer.Deserialize<SeedDatos>(await File.ReadAllTextAsync(rutaSeed), Json)
                    ?? throw new InvalidOperationException("seed.json vacío o inválido.");

        await using var db = await dbf.CreateDbContextAsync();

        var hayDatos = await db.Movimientos.AnyAsync() || await db.Toners.AnyAsync();
        if (hayDatos && !confirmado)
        {
            Console.WriteLine("ATENCIÓN: la base de datos ya tiene información. La importación BORRA TODO y recarga los datos iniciales.");
            Console.Write("Escriba SI para continuar: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "SI", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Importación cancelada.");
                return 2;
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync();

        // 1. Limpiar todo y reiniciar los Id.
        await db.Movimientos.ExecuteDeleteAsync();
        await db.ConteoDetalles.ExecuteDeleteAsync();
        await db.Conteos.ExecuteDeleteAsync();
        await db.Toners.ExecuteDeleteAsync();
        await db.Agencias.ExecuteDeleteAsync();
        // RESEED 0 solo en tablas que ya tuvieron filas; en una tabla nueva el primer Id sería 0.
        await db.Database.ExecuteSqlRawAsync(ReiniciarIdentidades);

        // 2. Catálogos
        var toners = datos.Toners.Select(t => new Toner
        {
            Codigo = t.Codigo, Modelo = t.Modelo, Marca = t.Marca, Color = t.Color, Tipo = t.Tipo,
            Nombre = t.Nombre, ImpresorasCompatibles = t.Impresoras, DescripcionPedido = t.DescripcionPedido,
            StockMinimo = t.StockMinimo, StockObjetivo = t.StockObjetivo
        }).ToList();
        db.Toners.AddRange(toners);

        var agencias = datos.Agencias.Select(a => new Agencia { Nombre = a.Nombre, Region = a.Region }).ToList();
        db.Agencias.AddRange(agencias);
        await db.SaveChangesAsync();

        var tonerPorCodigo = toners.ToDictionary(t => t.Codigo, StringComparer.OrdinalIgnoreCase);
        var agenciaPorNombre = agencias.ToDictionary(a => a.Nombre, StringComparer.OrdinalIgnoreCase);

        // 3. Historial de movimientos
        var importadoEn = DateTime.Now;
        foreach (var m in datos.Movimientos.OrderBy(m => m.Fecha))
        {
            if (!tonerPorCodigo.TryGetValue(m.Codigo, out var toner))
                throw new InvalidOperationException($"Movimiento con tóner desconocido: {m.Codigo} ({m.Origen})");
            if (!agenciaPorNombre.TryGetValue(m.Agencia, out var agencia))
                throw new InvalidOperationException($"Movimiento con agencia desconocida: {m.Agencia} ({m.Origen})");
            db.Movimientos.Add(new Movimiento
            {
                Fecha = m.Fecha, Tipo = m.Tipo, TonerId = toner.Id, Cantidad = m.Cantidad, AgenciaId = agencia.Id,
                Referencia = m.Referencia, Observacion = m.Observacion ?? $"Importado de {m.Origen}", CreadoEn = importadoEn
            });
        }
        await db.SaveChangesAsync();

        // 4. Conteo físico (stock inicial)
        var contados = datos.Conteo.Detalles
            .Where(d => !d.Pendiente && d.Cantidad is not null)
            .ToDictionary(d => tonerPorCodigo[d.Codigo].Id, d => d.Cantidad!.Value);
        var conteo = await ConteoService.AplicarAsync(db, datos.Conteo.Fecha, datos.Conteo.Observacion, contados);

        await tx.CommitAsync();

        await ImprimirResumenAsync(db, datos, conteo);
        return 0;
    }

    private static async Task ImprimirResumenAsync(AppDbContext db, SeedDatos datos, ConteoFisico conteo)
    {
        var stock = await InventarioService.StockPorTonerAsync(db, null);
        var movs = await db.Movimientos.AsNoTracking().ToListAsync();
        var toners = await db.Toners.AsNoTracking().OrderBy(t => t.Codigo).ToListAsync();
        var detalle = datos.Conteo.Detalles.ToDictionary(d => d.Codigo, StringComparer.OrdinalIgnoreCase);

        Console.WriteLine();
        Console.WriteLine("════════════════ IMPORTACIÓN COMPLETADA ════════════════");
        Console.WriteLine($"Tóner:        {toners.Count}");
        Console.WriteLine($"Agencias:     {await db.Agencias.CountAsync()}");
        Console.WriteLine($"Movimientos:  {movs.Count(m => m.Tipo != TipoMovimiento.Ajuste)} " +
                          $"({movs.Count(m => m.Tipo == TipoMovimiento.Entrada)} entradas, {movs.Count(m => m.Tipo == TipoMovimiento.Salida)} salidas, " +
                          $"{movs.Where(m => m.Tipo != TipoMovimiento.Ajuste).Min(m => m.Fecha):dd/MM/yyyy} – {movs.Where(m => m.Tipo != TipoMovimiento.Ajuste).Max(m => m.Fecha):dd/MM/yyyy})");
        Console.WriteLine($"Conteo físico #{conteo.Id} del {conteo.Fecha:dd/MM/yyyy}: {conteo.Detalles.Count} tóner contados, " +
                          $"{movs.Count(m => m.Tipo == TipoMovimiento.Ajuste)} ajustes generados");
        Console.WriteLine();
        Console.WriteLine($"{"CÓDIGO",-15}{"SUMINISTRO",-48}{"CONTEO",8}{"POST.",7}{"STOCK",7}  NOTA");
        Console.WriteLine(new string('─', 100));
        foreach (var t in toners)
        {
            detalle.TryGetValue(t.Codigo, out var d);
            var posteriores = movs.Where(m => m.TonerId == t.Id && m.Fecha > conteo.Fecha && m.Tipo != TipoMovimiento.Ajuste)
                .Sum(m => m.Tipo == TipoMovimiento.Salida ? -m.Cantidad : m.Cantidad);
            var txtConteo = d is { Pendiente: false, Cantidad: not null } ? d.Cantidad.ToString()! : "—";
            var nota = d switch
            {
                null => "no está en el conteo",
                { Pendiente: true } => "PENDIENTE: falta la cantidad del conteo",
                { Provisional: true } => "PROVISIONAL: " + d.Nota,
                _ => d.Nota ?? ""
            };
            var nombre = t.Nombre.Length > 46 ? t.Nombre[..45] + "…" : t.Nombre;
            Console.WriteLine($"{t.Codigo,-15}{nombre,-48}{txtConteo,8}{posteriores,7:+0;-0;0}{stock.GetValueOrDefault(t.Id),7}  {nota}");
        }
        Console.WriteLine(new string('─', 100));
        Console.WriteLine($"{"TOTAL",-63}{toners.Sum(t => stock.GetValueOrDefault(t.Id)),15}");
    }
}
