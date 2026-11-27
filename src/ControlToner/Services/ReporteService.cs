using System.Globalization;
using ClosedXML.Excel;
using ControlToner.Data;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Services;

public sealed record FilaReporte(int Cantidad, string Evento, string Suministro, DateOnly Fecha, string Destino);

public sealed record ResumenToner(Toner Toner, int Inicial, int Entradas, int Salidas, int Ajustes)
{
    public int Final => Inicial + Entradas - Salidas + Ajustes;
}

public sealed record ResumenAgencia(string Agencia, int Salidas);

public sealed record ReporteMensual(int Anio, int Mes, List<FilaReporte> Filas, List<ResumenToner> Resumen, List<ResumenAgencia> PorAgencia)
{
    public string NombreMes => ReporteService.NombreMes(Mes);
    public string NombreArchivo => $"CONTROL DE TONER {NombreMes} {Anio % 100:00}.xlsx";
    public string NombreArchivoPdf => Path.ChangeExtension(NombreArchivo, ".pdf");
    public int TotalEntradas => Filas.Where(f => f.Evento == "ENTRADA").Sum(f => f.Cantidad);
    public int TotalSalidas => Filas.Where(f => f.Evento == "SALIDA").Sum(f => f.Cantidad);
}

public class ReporteService(IDbContextFactory<AppDbContext> dbf)
{
    private static readonly CultureInfo Es = new("es-GT");

    public static string NombreMes(int mes) => Es.DateTimeFormat.GetMonthName(mes).ToUpper(Es);

    public async Task<ReporteMensual> GenerarAsync(int anio, int mes)
    {
        var desde = new DateOnly(anio, mes, 1);
        var hasta = desde.AddMonths(1).AddDays(-1);

        await using var db = await dbf.CreateDbContextAsync();

        var movs = await db.Movimientos.AsNoTracking()
            .Include(m => m.Toner).Include(m => m.Agencia)
            .Where(m => m.Fecha >= desde && m.Fecha <= hasta)
            .OrderBy(m => m.Fecha).ThenBy(m => m.Id)
            .ToListAsync();

        // El formato "CONTROL DE TONER" solo lleva entradas y salidas; los ajustes van en el RESUMEN.
        var filas = movs.Where(m => m.Tipo != TipoMovimiento.Ajuste)
            .Select(m => new FilaReporte(
                m.Cantidad,
                m.Tipo == TipoMovimiento.Entrada ? "ENTRADA" : "SALIDA",
                m.Toner.Nombre,
                m.Fecha,
                m.Agencia?.Nombre ?? MovimientoService.AgenciaCentral))
            .ToList();

        var inicial = await InventarioService.StockPorTonerAsync(db, desde.AddDays(-1));
        var toners = await db.Toners.AsNoTracking().OrderBy(t => t.Codigo).ToListAsync();

        // Los tóner desactivados (eliminados en Catálogos) solo aparecen en los meses en que tuvieron movimientos.
        var resumen = toners
            .Select(t => (Toner: t, DelToner: movs.Where(m => m.TonerId == t.Id).ToList()))
            .Where(x => x.Toner.Activo || x.DelToner.Count > 0)
            .Select(x => new ResumenToner(x.Toner,
                inicial.GetValueOrDefault(x.Toner.Id),
                x.DelToner.Where(m => m.Tipo == TipoMovimiento.Entrada).Sum(m => m.Cantidad),
                x.DelToner.Where(m => m.Tipo == TipoMovimiento.Salida).Sum(m => m.Cantidad),
                x.DelToner.Where(m => m.Tipo == TipoMovimiento.Ajuste).Sum(m => m.Cantidad)))
            .ToList();

        var porAgencia = movs.Where(m => m.Tipo == TipoMovimiento.Salida)
            .GroupBy(m => m.Agencia?.Nombre ?? "(SIN AGENCIA)")
            .Select(g => new ResumenAgencia(g.Key, g.Sum(m => m.Cantidad)))
            .OrderByDescending(r => r.Salidas).ThenBy(r => r.Agencia)
            .ToList();

        return new ReporteMensual(anio, mes, filas, resumen, porAgencia);
    }

    public byte[] ExportarExcel(ReporteMensual r)
    {
        using var wb = new XLWorkbook();

        // Hoja 1: formato "CONTROL DE TONER"
        var ws = wb.Worksheets.Add(r.NombreMes);
        string[] enc = ["CANTIDAD", "EVENTO", "SUMINISTRO", "FECHA", "DESTINO"];
        for (var i = 0; i < enc.Length; i++) ws.Cell(1, i + 1).Value = enc[i];
        var fila = 2;
        foreach (var f in r.Filas)
        {
            ws.Cell(fila, 1).Value = f.Cantidad;
            ws.Cell(fila, 2).Value = f.Evento;
            ws.Cell(fila, 3).Value = f.Suministro;
            ws.Cell(fila, 4).Value = f.Fecha.ToDateTime(TimeOnly.MinValue);
            ws.Cell(fila, 5).Value = f.Destino;
            fila++;
        }
        ws.Column(4).Style.DateFormat.Format = "dd/mm/yyyy";
        EstiloTabla(ws.Range(1, 1, Math.Max(1, fila - 1), enc.Length));
        ws.Column(1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Columns().AdjustToContents();
        ws.SheetView.FreezeRows(1);

        // Hoja 2: RESUMEN
        var rs = wb.Worksheets.Add("RESUMEN");
        rs.Cell(1, 1).Value = $"RESUMEN {r.NombreMes} {r.Anio}";
        rs.Cell(1, 1).Style.Font.Bold = true;
        rs.Cell(1, 1).Style.Font.FontSize = 14;

        string[] encR = ["CÓDIGO", "SUMINISTRO", "STOCK INICIAL", "ENTRADAS", "SALIDAS", "AJUSTES", "STOCK FINAL", "MÍNIMO", "ESTADO"];
        for (var i = 0; i < encR.Length; i++) rs.Cell(3, i + 1).Value = encR[i];
        fila = 4;
        foreach (var x in r.Resumen)
        {
            rs.Cell(fila, 1).Value = x.Toner.Codigo;
            rs.Cell(fila, 2).Value = x.Toner.Nombre;
            rs.Cell(fila, 3).Value = x.Inicial;
            rs.Cell(fila, 4).Value = x.Entradas;
            rs.Cell(fila, 5).Value = x.Salidas;
            rs.Cell(fila, 6).Value = x.Ajustes;
            rs.Cell(fila, 7).Value = x.Final;
            rs.Cell(fila, 8).Value = x.Toner.StockMinimo;
            var estado = x.Final <= 0 ? "AGOTADO" : x.Final <= x.Toner.StockMinimo ? "BAJO MÍNIMO" : "OK";
            rs.Cell(fila, 9).Value = estado;
            if (estado != "OK") rs.Cell(fila, 9).Style.Font.FontColor = XLColor.FromHtml("#D70015");
            fila++;
        }
        rs.Cell(fila, 2).Value = "TOTAL";
        for (var c = 3; c <= 7; c++)
            rs.Cell(fila, c).FormulaA1 = $"SUM({rs.Cell(4, c).Address}:{rs.Cell(fila - 1, c).Address})";
        rs.Row(fila).Style.Font.Bold = true;
        EstiloTabla(rs.Range(3, 1, fila, encR.Length));

        // Salidas por agencia
        var col = encR.Length + 2;
        rs.Cell(3, col).Value = "DESTINO";
        rs.Cell(3, col + 1).Value = "SALIDAS";
        fila = 4;
        foreach (var a in r.PorAgencia)
        {
            rs.Cell(fila, col).Value = a.Agencia;
            rs.Cell(fila, col + 1).Value = a.Salidas;
            fila++;
        }
        EstiloTabla(rs.Range(3, col, Math.Max(3, fila - 1), col + 1));
        rs.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>El mismo reporte en PDF (control, resumen y salidas por agencia).</summary>
    public byte[] ExportarPdf(ReporteMensual r) => ReportePdf.Generar(r);

    internal static void EstiloTabla(IXLRange rango)
    {
        var enc = rango.FirstRow();
        enc.Style.Font.Bold = true;
        enc.Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F2F7");
        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.OutsideBorderColor = XLColor.FromHtml("#C7C7CC");
        rango.Style.Border.InsideBorderColor = XLColor.FromHtml("#E5E5EA");
    }
}
