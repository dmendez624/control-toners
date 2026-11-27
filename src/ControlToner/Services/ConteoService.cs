using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

public class ConteoService(IDbContextFactory<AppDbContext> dbf, EventosInventario eventos)
{
    /// <summary>
    /// Registra un conteo físico. Por cada tóner contado guarda el stock del sistema a esa fecha
    /// y genera un movimiento de Ajuste por la diferencia (si la hay).
    /// </summary>
    public async Task<ConteoFisico> AplicarAsync(DateOnly fecha, string? observacion, IReadOnlyDictionary<int, int> contadoPorToner)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var conteo = await AplicarAsync(db, fecha, observacion, contadoPorToner);
        eventos.NotificarCambio();
        return conteo;
    }

    /// <summary>Versión que usa un contexto existente (la usa también la importación inicial).</summary>
    public static async Task<ConteoFisico> AplicarAsync(AppDbContext db, DateOnly fecha, string? observacion, IReadOnlyDictionary<int, int> contadoPorToner)
    {
        if (contadoPorToner.Count == 0) throw new ArgumentException("El conteo no tiene tóner.");
        if (contadoPorToner.Values.Any(v => v < 0)) throw new ArgumentException("Las cantidades contadas no pueden ser negativas.");

        var sistema = await InventarioService.StockPorTonerAsync(db, fecha);
        var conteo = new ConteoFisico { Fecha = fecha, Observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim() };

        foreach (var (tonerId, contado) in contadoPorToner)
        {
            var enSistema = sistema.GetValueOrDefault(tonerId);
            conteo.Detalles.Add(new ConteoDetalle { TonerId = tonerId, StockSistema = enSistema, StockContado = contado });
        }

        db.Conteos.Add(conteo);
        await db.SaveChangesAsync();

        foreach (var d in conteo.Detalles.Where(d => d.Diferencia != 0))
        {
            db.Movimientos.Add(new Movimiento
            {
                Fecha = fecha,
                Tipo = TipoMovimiento.Ajuste,
                TonerId = d.TonerId,
                Cantidad = d.Diferencia,
                ConteoId = conteo.Id,
                Observacion = $"Conteo físico #{conteo.Id}: sistema {d.StockSistema}, contado {d.StockContado}"
            });
        }
        await db.SaveChangesAsync();
        return conteo;
    }

    public async Task<List<ConteoFisico>> ListarAsync()
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Conteos.AsNoTracking()
            .Include(c => c.Detalles).ThenInclude(d => d.Toner)
            .OrderByDescending(c => c.Fecha).ThenByDescending(c => c.Id)
            .ToListAsync();
    }

    /// <summary>Elimina el conteo y sus ajustes (cascada).</summary>
    public async Task EliminarAsync(int id)
    {
        await using var db = await dbf.CreateDbContextAsync();
        await db.Movimientos.Where(m => m.ConteoId == id).ExecuteDeleteAsync();
        await db.Conteos.Where(c => c.Id == id).ExecuteDeleteAsync();
        eventos.NotificarCambio();
    }
}
