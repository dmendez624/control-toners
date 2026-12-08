using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

public sealed record LineaEntrada(int TonerId, int Cantidad);

public sealed class FiltroMovimientos
{
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    public TipoMovimiento? Tipo { get; set; }
    public int? TonerId { get; set; }
    public int? AgenciaId { get; set; }
}

public class MovimientoService(IDbContextFactory<AppDbContext> dbf, EventosInventario eventos)
{
    public const string AgenciaCentral = "CENTRAL";

    public async Task<Movimiento> RegistrarSalidaAsync(DateOnly fecha, int agenciaId, int tonerId, int cantidad, string? observacion = null)
    {
        if (cantidad <= 0) throw new ArgumentException("La cantidad debe ser mayor que cero.");
        await using var db = await dbf.CreateDbContextAsync();
        var mov = new Movimiento
        {
            Fecha = fecha,
            Tipo = TipoMovimiento.Salida,
            TonerId = tonerId,
            AgenciaId = agenciaId,
            Cantidad = cantidad,
            Observacion = Limpiar(observacion)
        };
        db.Movimientos.Add(mov);
        await db.SaveChangesAsync();
        eventos.NotificarCambio();
        return mov;
    }

    public async Task<int> RegistrarEntradaAsync(DateOnly fecha, string? referencia, string? observacion, IEnumerable<LineaEntrada> lineas)
    {
        var validas = lineas.Where(l => l.Cantidad > 0).ToList();
        if (validas.Count == 0) throw new ArgumentException("Agrega al menos un tóner con cantidad mayor que cero.");

        await using var db = await dbf.CreateDbContextAsync();
        var central = await ObtenerCentralAsync(db);
        foreach (var l in validas)
        {
            db.Movimientos.Add(new Movimiento
            {
                Fecha = fecha,
                Tipo = TipoMovimiento.Entrada,
                TonerId = l.TonerId,
                Cantidad = l.Cantidad,
                AgenciaId = central.Id,
                Referencia = Limpiar(referencia),
                Observacion = Limpiar(observacion)
            });
        }
        await db.SaveChangesAsync();
        eventos.NotificarCambio();
        return validas.Count;
    }

    public async Task<List<Movimiento>> ListarAsync(FiltroMovimientos f, int? maximo = null)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var q = db.Movimientos.AsNoTracking().Include(m => m.Toner).Include(m => m.Agencia).AsQueryable();
        if (f.Desde is { } d) q = q.Where(m => m.Fecha >= d);
        if (f.Hasta is { } h) q = q.Where(m => m.Fecha <= h);
        if (f.Tipo is { } t) q = q.Where(m => m.Tipo == t);
        if (f.TonerId is { } ti) q = q.Where(m => m.TonerId == ti);
        if (f.AgenciaId is { } ai) q = q.Where(m => m.AgenciaId == ai);
        q = q.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id);
        if (maximo is { } max) q = q.Take(max);
        return await q.ToListAsync();
    }

    public async Task<List<Movimiento>> UltimasSalidasAsync(int cantidad = 8)
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Movimientos.AsNoTracking().Include(m => m.Toner).Include(m => m.Agencia)
            .Where(m => m.Tipo == TipoMovimiento.Salida)
            .OrderByDescending(m => m.CreadoEn).ThenByDescending(m => m.Id)
            .Take(cantidad).ToListAsync();
    }

    public async Task ActualizarAsync(int id, DateOnly fecha, int tonerId, int? agenciaId, int cantidad, string? referencia, string? observacion)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var m = await db.Movimientos.FindAsync(id) ?? throw new InvalidOperationException("El movimiento ya no existe.");
        if (m.Tipo == TipoMovimiento.Ajuste)
            throw new InvalidOperationException("Los ajustes del conteo físico son el stock inicial y no se pueden modificar.");
        if (cantidad <= 0) throw new ArgumentException("La cantidad debe ser mayor que cero.");
        if (m.Tipo == TipoMovimiento.Salida && agenciaId is null) throw new ArgumentException("La salida necesita una agencia.");

        m.Fecha = fecha;
        m.TonerId = tonerId;
        m.AgenciaId = agenciaId;
        m.Cantidad = cantidad;
        m.Referencia = Limpiar(referencia);
        m.Observacion = Limpiar(observacion);
        await db.SaveChangesAsync();
        eventos.NotificarCambio();
    }

    public async Task EliminarAsync(int id)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var m = await db.Movimientos.FindAsync(id);
        if (m is null) return;
        if (m.Tipo == TipoMovimiento.Ajuste)
            throw new InvalidOperationException("Los ajustes del conteo físico son el stock inicial y no se pueden eliminar.");
        db.Movimientos.Remove(m);
        await db.SaveChangesAsync();
        eventos.NotificarCambio();
    }

    public static async Task<Agencia> ObtenerCentralAsync(AppDbContext db)
    {
        var central = await db.Agencias.FirstOrDefaultAsync(a => a.Nombre == AgenciaCentral);
        if (central is null)
        {
            central = new Agencia { Nombre = AgenciaCentral };
            db.Agencias.Add(central);
            await db.SaveChangesAsync();
        }
        return central;
    }

    private static string? Limpiar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
