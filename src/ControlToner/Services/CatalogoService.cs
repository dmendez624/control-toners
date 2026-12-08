using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

public class CatalogoService(IDbContextFactory<AppDbContext> dbf, EventosInventario eventos)
{
    public async Task<List<Toner>> TonersAsync(bool soloActivos = false)
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Toners.AsNoTracking()
            .Where(t => !soloActivos || t.Activo)
            .OrderBy(t => t.Codigo)
            .ToListAsync();
    }

    public async Task<List<Agencia>> AgenciasAsync(bool soloActivas = false)
    {
        await using var db = await dbf.CreateDbContextAsync();
        return await db.Agencias.AsNoTracking()
            .Where(a => !soloActivas || a.Activa)
            .OrderBy(a => a.Nombre)
            .ToListAsync();
    }

    /// <summary>Agencias ordenadas por uso reciente en salidas (las más usadas primero).</summary>
    public async Task<List<Agencia>> AgenciasPorUsoAsync()
    {
        await using var db = await dbf.CreateDbContextAsync();
        var desde = DateOnly.FromDateTime(DateTime.Today).AddMonths(-3);
        var uso = await db.Movimientos.Where(m => m.Tipo == TipoMovimiento.Salida && m.Fecha >= desde && m.AgenciaId != null)
            .GroupBy(m => m.AgenciaId!.Value)
            .Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N);
        var agencias = await db.Agencias.AsNoTracking().Where(a => a.Activa).ToListAsync();
        return agencias.OrderByDescending(a => uso.GetValueOrDefault(a.Id)).ThenBy(a => a.Nombre).ToList();
    }

    /// <summary>Ids de los tóner que más ha pedido una agencia en los últimos meses (más unidades primero).</summary>
    public async Task<List<int>> TonersMasPedidosAsync(int agenciaId, int meses = 6)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var desde = DateOnly.FromDateTime(DateTime.Today).AddMonths(-meses);
        return await db.Movimientos
            .Where(m => m.Tipo == TipoMovimiento.Salida && m.AgenciaId == agenciaId && m.Fecha >= desde)
            .GroupBy(m => m.TonerId)
            .Select(g => new { g.Key, Unidades = g.Sum(m => m.Cantidad), Ultima = g.Max(m => m.Fecha) })
            .OrderByDescending(x => x.Unidades).ThenByDescending(x => x.Ultima)
            .Select(x => x.Key)
            .ToListAsync();
    }

    public async Task GuardarTonerAsync(Toner t)
    {
        t.Codigo = t.Codigo.Trim().ToUpperInvariant();
        t.Nombre = t.Nombre.Trim().ToUpperInvariant();
        t.Modelo = t.Modelo.Trim();
        t.Marca = t.Marca.Trim();
        t.DescripcionPedido = string.IsNullOrWhiteSpace(t.DescripcionPedido) ? t.Nombre : t.DescripcionPedido.Trim();
        if (string.IsNullOrWhiteSpace(t.Codigo)) throw new ArgumentException("El código es obligatorio.");
        if (string.IsNullOrWhiteSpace(t.Nombre)) throw new ArgumentException("El nombre es obligatorio.");
        if (t.StockMinimo < 0 || t.StockObjetivo < 0) throw new ArgumentException("Los stocks no pueden ser negativos.");
        if (t.StockObjetivo < t.StockMinimo) throw new ArgumentException("El stock objetivo debe ser mayor o igual al mínimo.");

        await using var db = await dbf.CreateDbContextAsync();
        if (await db.Toners.AnyAsync(x => x.Codigo == t.Codigo && x.Id != t.Id))
            throw new ArgumentException($"Ya existe un tóner con el código {t.Codigo}.");

        if (t.Id == 0) db.Toners.Add(t); else db.Toners.Update(t);
        await db.SaveChangesAsync();
        eventos.NotificarCambio();
    }

    public async Task GuardarAgenciaAsync(Agencia a)
    {
        a.Nombre = a.Nombre.Trim().ToUpperInvariant();
        a.Region = string.IsNullOrWhiteSpace(a.Region) ? null : a.Region.Trim();
        if (string.IsNullOrWhiteSpace(a.Nombre)) throw new ArgumentException("El nombre es obligatorio.");

        await using var db = await dbf.CreateDbContextAsync();
        if (await db.Agencias.AnyAsync(x => x.Nombre == a.Nombre && x.Id != a.Id))
            throw new ArgumentException($"Ya existe la agencia {a.Nombre}.");

        if (a.Id == 0) db.Agencias.Add(a); else db.Agencias.Update(a);
        await db.SaveChangesAsync();
    }

    /// <summary>Elimina si no tiene movimientos; si los tiene, lo desactiva.</summary>
    public async Task<bool> EliminarTonerAsync(int id)
    {
        await using var db = await dbf.CreateDbContextAsync();
        var usado = await db.Movimientos.AnyAsync(m => m.TonerId == id) || await db.ConteoDetalles.AnyAsync(d => d.TonerId == id);
        if (usado)
        {
            await db.Toners.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Activo, false));
            eventos.NotificarCambio();
            return false;
        }
        await db.Toners.Where(t => t.Id == id).ExecuteDeleteAsync();
        eventos.NotificarCambio();
        return true;
    }

    public async Task<bool> EliminarAgenciaAsync(int id)
    {
        await using var db = await dbf.CreateDbContextAsync();
        if (await db.Movimientos.AnyAsync(m => m.AgenciaId == id))
        {
            await db.Agencias.Where(a => a.Id == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.Activa, false));
            return false;
        }
        await db.Agencias.Where(a => a.Id == id).ExecuteDeleteAsync();
        return true;
    }
}
