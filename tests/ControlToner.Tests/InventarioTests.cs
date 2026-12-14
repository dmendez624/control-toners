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

    }

    [Fact]
    public async Task Los_ajustes_del_stock_inicial_no_se_pueden_eliminar_ni_editar()
    {
        await bd.CargarSeedAsync();
        Movimiento ajuste;
        await using (var db = bd.Fabrica.CreateDbContext())
        {
            // Conteo #1 del 25/11/2026 = stock inicial del sistema.
            ajuste = await db.Movimientos.FirstAsync(m => m.Tipo == TipoMovimiento.Ajuste && m.Fecha == new DateOnly(2026, 11, 25));
        }
        var antes = await StockPorCodigoAsync();
        var mov = new MovimientoService(bd.Fabrica, _eventos);

        await Assert.ThrowsAsync<InvalidOperationException>(() => mov.EliminarAsync(ajuste.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            mov.ActualizarAsync(ajuste.Id, ajuste.Fecha, ajuste.TonerId, null, 1, null, null));

        await using (var db = bd.Fabrica.CreateDbContext())
        {
            Assert.True(await db.Movimientos.AnyAsync(m => m.Id == ajuste.Id && m.Cantidad == ajuste.Cantidad));
        }
        Assert.Equal(antes, await StockPorCodigoAsync()); // siguen sumando al stock

        // Y siguen saliendo en el RESUMEN del reporte de noviembre como ajustes.
        var r = await new ReporteService(bd.Fabrica).GenerarAsync(2026, 11);
        Assert.NotEqual(0, r.Resumen.Sum(x => Math.Abs(x.Ajustes)));
    }

    [Fact]
    public async Task Ajustar_stock_deja_la_cantidad_real_con_motivo_y_se_puede_deshacer()
    {
        await bd.CargarSeedAsync();
        int w1510;
        await using (var db = bd.Fabrica.CreateDbContext())
            w1510 = (await db.Toners.SingleAsync(t => t.Codigo == "W1510A")).Id;
        var mov = new MovimientoService(bd.Fabrica, _eventos);
        var antes = (await StockPorCodigoAsync())["W1510A"];

        var ajuste = await mov.AjustarStockAsync(w1510, antes + 2, "Conteo físico", "  estaban en otra caja ");
        Assert.Equal(antes + 2, (await StockPorCodigoAsync())["W1510A"]);
        Assert.Equal(TipoMovimiento.Ajuste, ajuste.Tipo);
        Assert.Equal(2, ajuste.Cantidad);
        Assert.Null(ajuste.ConteoId);
        Assert.Equal("Conteo físico", ajuste.Referencia);
        Assert.Equal($"Sistema {antes}, real {antes + 2} · estaban en otra caja", ajuste.Observacion);

        // Hacia abajo también; y si ya cuadra, no se registra nada.
        await mov.AjustarStockAsync(w1510, antes - 1, "Tóner dañado o defectuoso");
        Assert.Equal(antes - 1, (await StockPorCodigoAsync())["W1510A"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => mov.AjustarStockAsync(w1510, antes - 1, "Conteo físico"));
        await Assert.ThrowsAsync<ArgumentException>(() => mov.AjustarStockAsync(w1510, -1, "Conteo físico"));

        // Un ajuste manual no se edita, pero sí se elimina (a diferencia del stock inicial).
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            mov.ActualizarAsync(ajuste.Id, ajuste.Fecha, w1510, null, 1, null, null));
        await mov.EliminarAsync(ajuste.Id);
        Assert.Equal(antes - 3, (await StockPorCodigoAsync())["W1510A"]);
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

    [Fact]
    public async Task El_Excel_del_pedido_tiene_exactamente_el_formato_de_Compras()
    {
        await bd.CargarSeedAsync();
        var pedidos = new PedidoService(new InventarioService(bd.Fabrica));
        var lineas = await pedidos.SugerirAsync();
        foreach (var l in lineas) l.Cantidad = 0;
        var w1510 = lineas.Single(l => l.Item.Toner.Codigo == "W1510A");
        var cf226 = lineas.Single(l => l.Item.Toner.Codigo == "CF226A");
        var w2131 = lineas.Single(l => l.Item.Toner.Codigo == "W2131A");
        w1510.Cantidad = 5;
        cf226.Cantidad = 2;
        w2131.Cantidad = 3;

        using var wb = new XLWorkbook(new MemoryStream(pedidos.ExportarExcel(lineas)));
        var hoja = Assert.Single(wb.Worksheets);                        // una sola hoja
        Assert.Equal("A1:B4", hoja.RangeUsed()!.RangeAddress.ToString()); // desde A1, encabezado + 3 tóner (los de 0 no van)

        Assert.Equal("Suministro", hoja.Cell("A1").GetString());
        Assert.Equal("Cantidad", hoja.Cell("B1").GetString());
        foreach (var c in new[] { hoja.Cell("A1"), hoja.Cell("B1") })
        {
            Assert.Equal("FFFFFF00", c.Style.Fill.BackgroundColor.Color.ToArgb().ToString("X8"));
            Assert.True(c.Style.Font.Bold);
            Assert.Equal("FF000000", c.Style.Font.FontColor.Color.ToArgb().ToString("X8"));
        }

        var descripciones = new[] { w1510, cf226, w2131 }.Select(l => l.Item.Toner.DescripcionPedido).ToHashSet();
        for (var f = 2; f <= 4; f++)
        {
            Assert.Contains(hoja.Cell(f, 1).GetString(), descripciones);
            Assert.Equal(XLAlignmentHorizontalValues.Left, hoja.Cell(f, 1).Style.Alignment.Horizontal);
            Assert.Equal(XLAlignmentHorizontalValues.Center, hoja.Cell(f, 2).Style.Alignment.Horizontal);
            Assert.True(hoja.Cell(f, 2).GetValue<int>() > 0);
        }

        foreach (var c in hoja.Range("A1:B4").Cells())
        {
            var b = c.Style.Border;
            Assert.All(new[] { b.TopBorder, b.BottomBorder, b.LeftBorder, b.RightBorder }, s => Assert.Equal(XLBorderStyleValues.Thin, s));
            Assert.All(new[] { b.TopBorderColor, b.BottomBorderColor, b.LeftBorderColor, b.RightBorderColor },
                k => Assert.Equal("FF000000", k.Color.ToArgb().ToString("X8")));
        }

        var largo = descripciones.Max(d => d.Length);
        Assert.True(hoja.Column(1).Width >= largo, "La columna A debe dejar leer la descripción completa.");
        Assert.True(hoja.Column(2).Width < hoja.Column(1).Width / 2, "La columna B debe ser angosta.");
        Assert.True(hoja.Cell("A5").IsEmpty() && hoja.Cell("C1").IsEmpty());
    }
}
