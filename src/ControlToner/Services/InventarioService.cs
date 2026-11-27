using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

public enum EstadoStock { Ok, Bajo, Agotado }

public sealed record StockItem(Toner Toner, int Stock, double ConsumoMensual)
{
    /// <summary>Alerta cuando el stock llega al mínimo (punto de pedido) o lo baja.</summary>
    public EstadoStock Estado =>
        Stock <= 0 ? EstadoStock.Agotado :
        Stock <= Toner.StockMinimo ? EstadoStock.Bajo :
        EstadoStock.Ok;

    public bool RequierePedido => Estado != EstadoStock.Ok;

    /// <summary>StockObjetivo − stock actual, solo si está en o bajo el mínimo.</summary>
    public int CantidadSugerida => RequierePedido ? Math.Max(0, Toner.StockObjetivo - Stock) : 0;
}

/// <summary>Cálculo de stock: siempre es la suma de movimientos (entradas − salidas ± ajustes).</summary>
public class InventarioService(IDbContextFactory<AppDbContext> dbf)
{
    public const int MesesConsumo = 3;

    public async Task<List<StockItem>> ObtenerStockAsync(bool soloActivos = true)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var desde = hoy.AddMonths(-MesesConsumo);

        var toners = await db.Toners.AsNoTracking()
            .Where(t => !soloActivos || t.Activo)
            .OrderBy(t => t.Codigo)
            .ToListAsync();

        var stock = await StockPorTonerAsync(db, null);

        var consumo = await db.Movimientos.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimiento.Salida && m.Fecha > desde && m.Fecha <= hoy)
            .GroupBy(m => m.TonerId)
            .Select(g => new { g.Key, Total = g.Sum(m => m.Cantidad) })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

        return toners.Select(t => new StockItem(
                t,
                stock.GetValueOrDefault(t.Id),
                Math.Round(consumo.GetValueOrDefault(t.Id) / (double)MesesConsumo, 1)))
            .ToList();
    }

    /// <summary>Stock por tóner hasta una fecha (inclusive). Sin fecha = stock actual.</summary>
    public static async Task<Dictionary<int, int>> StockPorTonerAsync(AppDbContext db, DateOnly? hasta)
    {
        var q = db.Movimientos.AsNoTracking();
        if (hasta is { } h) q = q.Where(m => m.Fecha <= h);
        return await q.GroupBy(m => m.TonerId)
            .Select(g => new
            {
                g.Key,
                Total = g.Sum(m => m.Tipo == TipoMovimiento.Salida ? -m.Cantidad : m.Cantidad)
            })
            .ToDictionaryAsync(x => x.Key, x => x.Total);
    }

    public async Task<int> StockDeAsync(int tonerId)
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Movimientos.Where(m => m.TonerId == tonerId)
            .SumAsync(m => m.Tipo == TipoMovimiento.Salida ? -m.Cantidad : m.Cantidad);
    }

    public async Task<int> ContarAlertasAsync()
    {
        var items = await ObtenerStockAsync();
        return items.Count(i => i.RequierePedido);
    }
}
