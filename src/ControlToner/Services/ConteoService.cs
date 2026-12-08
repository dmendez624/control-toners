using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

/// <summary>
/// Conteo físico. La pantalla se quitó (los técnicos corrigen desde Salida, Entrada y Movimientos), pero el conteo #1
/// del 25/11/2026 es el STOCK INICIAL de todo el sistema: sus ajustes siguen sumando al stock y salen en Movimientos y
/// en el RESUMEN del reporte. Por eso aquí no hay forma de listar ni eliminar conteos, y MovimientoService rechaza
/// editar o eliminar un Ajuste.
/// </summary>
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

    /// <summary>Versión que usa un contexto existente (la usa la importación inicial).</summary>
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
}
