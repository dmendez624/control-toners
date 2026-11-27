using System.Text.Json;
using ClosedXML.Excel;
using ControlToner.Data;
using ControlToner.Services;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Tests;

[Collection("bd")]
public class InventarioTests(BaseDatosPrueba bd)
{
    private readonly EventosInventario _eventos = new();

    private async Task<Dictionary<string, int>> StockPorCodigoAsync()
    {
        var items = await new InventarioService(bd.Fabrica).ObtenerStockAsync(soloActivos: false);
        return items.ToDictionary(i => i.Toner.Codigo, i => i.Stock);
    }

    [Fact]
    public async Task La_importacion_carga_catalogos_historial_y_el_stock_cuadra_con_el_conteo()
    {
        await bd.CargarSeedAsync();

        await using var db = bd.Fabrica.CreateDbContext();
        Assert.Equal(18, await db.Toners.CountAsync());
        Assert.False(await db.Toners.AnyAsync(t => t.Marca == "Kyocera")); // no se controla en este sistema
        Assert.Equal(28, await db.Agencias.CountAsync());
        Assert.Equal(93, await db.Movimientos.CountAsync(m => m.Tipo != TipoMovimiento.Ajuste));
        Assert.Equal(1, await db.Conteos.CountAsync());

        // El duplicado de 40 x W1510A del 20/11 se cargó una sola vez.
        Assert.Equal(1, await db.Movimientos.CountAsync(m =>
            m.Tipo == TipoMovimiento.Entrada && m.Fecha == new DateOnly(2026, 11, 20) && m.Toner.Codigo == "W1510A"));

        // Sin movimientos posteriores al 25/11, el stock de cada tóner contado = lo contado.
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(BaseDatosPrueba.RutaSeed));
        var stock = await StockPorCodigoAsync();
        foreach (var d in json.RootElement.GetProperty("conteo").GetProperty("detalles").EnumerateArray())
        {
            if (d.GetProperty("pendiente").GetBoolean()) continue;
            Assert.Equal(d.GetProperty("cantidad").GetInt32(), stock[d.GetProperty("codigo").GetString()!]);
        }

        // Se puede volver a correr y queda igual.
        await bd.CargarSeedAsync();
        Assert.Equal(stock, await StockPorCodigoAsync());
    }

    [Fact]
    public async Task Salida_y_entrada_modifican_el_stock()
    {
        await bd.CargarSeedAsync();
        var mov = new MovimientoService(bd.Fabrica, _eventos);
        int w1510, coban;
        await using (var db = bd.Fabrica.CreateDbContext())
        {
            w1510 = (await db.Toners.SingleAsync(t => t.Codigo == "W1510A")).Id;
            coban = (await db.Agencias.SingleAsync(a => a.Nombre == "COBAN")).Id;
        }
        var antes = (await StockPorCodigoAsync())["W1510A"];

        var salida = await mov.RegistrarSalidaAsync(new DateOnly(2026, 11, 27), coban, w1510, 3);
        Assert.Equal(antes - 3, (await StockPorCodigoAsync())["W1510A"]);

        await mov.RegistrarEntradaAsync(new DateOnly(2026, 11, 27), "Factura X", null, [new LineaEntrada(w1510, 10)]);
        Assert.Equal(antes + 7, (await StockPorCodigoAsync())["W1510A"]);

        await mov.EliminarAsync(salida.Id);
        Assert.Equal(antes + 10, (await StockPorCodigoAsync())["W1510A"]);

        await Assert.ThrowsAsync<ArgumentException>(() => mov.RegistrarSalidaAsync(new DateOnly(2026, 11, 27), coban, w1510, 0));
    }

    [Fact]
    public async Task El_conteo_genera_ajustes_y_deja_el_stock_igual_a_lo_contado()
    {
        await bd.CargarSeedAsync();
        int cf226, w2131;
        await using (var db = bd.Fabrica.CreateDbContext())
        {
            cf226 = (await db.Toners.SingleAsync(t => t.Codigo == "CF226A")).Id;
            w2131 = (await db.Toners.SingleAsync(t => t.Codigo == "W2131A")).Id;
        }
        var antes = await StockPorCodigoAsync();

        var servicio = new ConteoService(bd.Fabrica, _eventos);
        var conteo = await servicio.AplicarAsync(new DateOnly(2026, 11, 27), "prueba",
            new Dictionary<int, int> { [cf226] = 3, [w2131] = antes["W2131A"] });

        var despues = await StockPorCodigoAsync();
        Assert.Equal(3, despues["CF226A"]);
        Assert.Equal(antes["W2131A"], despues["W2131A"]);

        await using (var db = bd.Fabrica.CreateDbContext())
        {
            var ajuste = Assert.Single(await db.Movimientos.Where(m => m.ConteoId == conteo.Id).ToListAsync()); // solo el que tenía diferencia
            Assert.Equal(3 - antes["CF226A"], ajuste.Cantidad);
        }

        await servicio.EliminarAsync(conteo.Id);
        Assert.Equal(antes, await StockPorCodigoAsync());
    }

    [Fact]
    public async Task El_reporte_mensual_respeta_el_formato_CONTROL_DE_TONER_y_trae_RESUMEN()
    {
        await bd.CargarSeedAsync();
        var servicio = new ReporteService(bd.Fabrica);
        var r = await servicio.GenerarAsync(2026, 11);

        Assert.Equal("CONTROL DE TONER NOVIEMBRE 26.xlsx", r.NombreArchivo);
        Assert.Equal(95, r.TotalEntradas); // 4 x 5 (213A) + 40 (W1510A) + 20 (CF258A) + 15 (S015337)
        Assert.All(r.Filas, f => Assert.Contains(f.Evento, new[] { "ENTRADA", "SALIDA" }));

        using var wb = new XLWorkbook(new MemoryStream(servicio.ExportarExcel(r)));
        Assert.Equal(["NOVIEMBRE", "RESUMEN"], wb.Worksheets.Select(w => w.Name));

        var hoja = wb.Worksheet("NOVIEMBRE");
        Assert.Equal(["CANTIDAD", "EVENTO", "SUMINISTRO", "FECHA", "DESTINO"],
            Enumerable.Range(1, 5).Select(c => hoja.Cell(1, c).GetString()));
        Assert.Equal(r.Filas.Count + 1, hoja.LastRowUsed()!.RowNumber());
        Assert.Equal(new DateTime(2026, 11, 2), hoja.Cell(2, 4).GetDateTime());

        // Stock final del RESUMEN = stock actual (no hay movimientos después de noviembre).
        var stock = await StockPorCodigoAsync();
        Assert.All(r.Resumen, x => Assert.Equal(stock[x.Toner.Codigo], x.Final));
    }

    [Fact]
    public async Task Un_toner_eliminado_no_aparece_en_el_reporte_de_meses_sin_movimientos()
    {
        await bd.CargarSeedAsync();
        int cf280;
        await using (var db = bd.Fabrica.CreateDbContext())
            cf280 = (await db.Toners.SingleAsync(t => t.Codigo == "CF280A")).Id; // tiene stock (16) y ajuste en noviembre

        // Al tener movimientos, «eliminar» lo desactiva.
        Assert.False(await new CatalogoService(bd.Fabrica, _eventos).EliminarTonerAsync(cf280));

        var reportes = new ReporteService(bd.Fabrica);
        Assert.Contains((await reportes.GenerarAsync(2026, 11)).Resumen, x => x.Toner.Codigo == "CF280A"); // tuvo ajuste en el mes
        Assert.DoesNotContain((await reportes.GenerarAsync(2026, 12)).Resumen, x => x.Toner.Codigo == "CF280A");
    }

    [Fact]
    public async Task El_reporte_mensual_se_exporta_a_PDF()
    {
        await bd.CargarSeedAsync();
        var servicio = new ReporteService(bd.Fabrica);
        var r = await servicio.GenerarAsync(2026, 11);
        Assert.Equal("CONTROL DE TONER NOVIEMBRE 26.pdf", r.NombreArchivoPdf);

        var bytes = servicio.ExportarPdf(r);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));

        using var pdf = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(bytes), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount >= 2); // 32 movimientos + resumen + agencias no caben en una hoja

        if (Environment.GetEnvironmentVariable("CT_PDF_SALIDA") is { Length: > 0 } ruta)
            await File.WriteAllBytesAsync(ruta, bytes); // para revisarlo a mano
    }

    [Fact]
    public async Task El_pedido_sugerido_completa_hasta_el_objetivo_y_exporta_Suministro_Cantidad()
    {
        await bd.CargarSeedAsync();
        await using (var db = bd.Fabrica.CreateDbContext())
        {
            // Dejar CF226A en su mínimo: stock 9 -> 2 (mínimo 2, objetivo 6).
            var t = await db.Toners.SingleAsync(x => x.Codigo == "CF226A");
            var central = await db.Agencias.SingleAsync(a => a.Nombre == "CENTRAL");
            db.Movimientos.Add(new Movimiento
            {
                Fecha = new DateOnly(2026, 11, 27), Tipo = TipoMovimiento.Salida, TonerId = t.Id, AgenciaId = central.Id, Cantidad = 7
            });
            await db.SaveChangesAsync();
        }

        var pedidos = new PedidoService(new InventarioService(bd.Fabrica));
        var lineas = await pedidos.SugerirAsync();
        var cf226 = lineas.Single(l => l.Item.Toner.Codigo == "CF226A");
        Assert.True(cf226.Item.RequierePedido);
        Assert.Equal(4, cf226.Sugerida);
        Assert.All(lineas.Where(l => !l.Item.RequierePedido), l => Assert.Equal(0, l.Sugerida));

        cf226.Cantidad = 10; // la cantidad es editable
        using var wb = new XLWorkbook(new MemoryStream(pedidos.ExportarExcel(lineas)));
        var hoja = wb.Worksheet(1);
        Assert.Equal("Suministro", hoja.Cell(1, 1).GetString());
        Assert.Equal("Cantidad", hoja.Cell(1, 2).GetString());
        var filas = hoja.RowsUsed().Skip(1).ToDictionary(f => f.Cell(1).GetString(), f => f.Cell(2).GetValue<int>());
        Assert.Equal(lineas.Count(l => l.Cantidad > 0), filas.Count);
        Assert.Equal(10, filas["Cartucho Negro HP LaserJet Pro M402/MFP M426 (26A - CF226A)"]);
    }
}
