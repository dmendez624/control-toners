using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace ControlToner.Services;

/// <summary>
/// Genera el reporte mensual en PDF (A4 vertical): encabezado, indicadores, tabla «CONTROL DE TONER»,
/// RESUMEN por tóner y salidas por agencia. Usa PDFsharp/MigraDoc (licencia MIT) con la fuente Segoe UI de Windows.
/// </summary>
internal static class ReportePdf
{
    private const string Fuente = "Segoe UI";
    private static readonly CultureInfo Es = new("es-GT");

    // Paleta (la misma de la app, modo claro)
    private static readonly Color Texto = Rgb(0x1C, 0x1C, 0x1E);
    private static readonly Color Secundario = Rgb(0x8E, 0x8E, 0x93);
    private static readonly Color Acento = Rgb(0x00, 0x7A, 0xFF);
    private static readonly Color Verde = Rgb(0x24, 0x8A, 0x3D);
    private static readonly Color Rojo = Rgb(0xD7, 0x00, 0x15);
    private static readonly Color Naranja = Rgb(0xC9, 0x34, 0x00);
    private static readonly Color Fondo = Rgb(0xF2, 0xF2, 0xF7);
    private static readonly Color Linea = Rgb(0xE5, 0xE5, 0xEA);

    static ReportePdf()
    {
        GlobalFontSettings.FontResolver ??= new FuentesWindows();
    }

    public static byte[] Generar(ReporteMensual r)
    {
        var doc = new Document();
        doc.Info.Title = $"CONTROL DE TONER {r.NombreMes} {r.Anio}";
        doc.Info.Author = "FAFIDESS · Sistemas";
        Estilos(doc);

        var s = doc.AddSection();
        s.PageSetup = doc.DefaultPageSetup.Clone();
        s.PageSetup.PageFormat = PageFormat.A4;
        s.PageSetup.TopMargin = Unit.FromCentimeter(1.6);
        s.PageSetup.BottomMargin = Unit.FromCentimeter(1.8);
        s.PageSetup.LeftMargin = s.PageSetup.RightMargin = Unit.FromCentimeter(1.5);
        s.PageSetup.FooterDistance = Unit.FromCentimeter(0.8);
        Pie(s, r);

        // Encabezado
        var p = s.AddParagraph("FAFIDESS · SISTEMAS");
        p.Format.Font.Size = 8;
        p.Format.Font.Color = Acento;
        p.Format.Font.Bold = true;
        p = s.AddParagraph($"Control de tóner · {Capital(r.NombreMes)} {r.Anio}");
        p.Format.Font.Size = 20;
        p.Format.Font.Bold = true;
        p.Format.SpaceBefore = 2;
        p = s.AddParagraph($"Movimientos del 01/{r.Mes:00}/{r.Anio} al {DateTime.DaysInMonth(r.Anio, r.Mes)}/{r.Mes:00}/{r.Anio}");
        p.Format.Font.Color = Secundario;
        p.Format.SpaceAfter = 14;

        Indicadores(s, r);
        Control(s, r);
        Resumen(s, r);
        PorAgencia(s, r);

        var render = new PdfDocumentRenderer { Document = doc };
        render.RenderDocument();
        using var ms = new MemoryStream();
        render.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }

    // ---------------------------------------------------------------- secciones

    private static void Indicadores(Section s, ReporteMensual r)
    {
        var aj = r.Resumen.Sum(x => x.Ajustes);
        (string Etiqueta, string Valor, string Pista)[] datos =
        [
            ("SALIDAS", r.TotalSalidas.ToString(Es), "unidades entregadas"),
            ("ENTRADAS", r.TotalEntradas.ToString(Es), "unidades recibidas"),
            ("AGENCIAS", r.PorAgencia.Count.ToString(Es), "con al menos una salida"),
            ("STOCK AL CIERRE", r.Resumen.Sum(x => x.Final).ToString(Es), aj == 0 ? "sin ajustes en el mes" : $"ajustes por conteo: {aj:+0;−0}"),
        ];

        var t = s.AddTable();
        t.Borders.Visible = false;
        t.TopPadding = t.BottomPadding = Unit.FromPoint(8);
        t.LeftPadding = Unit.FromPoint(10);
        for (var i = 0; i < datos.Length; i++)
        {
            if (i > 0) t.AddColumn(Unit.FromCentimeter(0.3)); // separación
            t.AddColumn(Unit.FromCentimeter((18 - 0.3 * 3) / 4));
        }
        var fila = t.AddRow();
        for (var i = 0; i < datos.Length; i++)
        {
            var c = fila.Cells[i * 2];
            c.Shading.Color = Fondo;
            var e = c.AddParagraph(datos[i].Etiqueta);
            e.Format.Font.Size = 7;
            e.Format.Font.Bold = true;
            e.Format.Font.Color = Secundario;
            var v = c.AddParagraph(datos[i].Valor);
            v.Format.Font.Size = 18;
            v.Format.Font.Bold = true;
            var h = c.AddParagraph(datos[i].Pista);
            h.Format.Font.Size = 7;
            h.Format.Font.Color = Secundario;
        }
    }

    private static void Control(Section s, ReporteMensual r)
    {
        Titulo(s, "Control de tóner", $"{r.Filas.Count} movimientos · entradas y salidas en orden de fecha");

        var t = Tabla(s, [(1.9, "CANTIDAD", true), (2.0, "EVENTO", false), (7.9, "SUMINISTRO", false), (2.2, "FECHA", false), (4.0, "DESTINO", false)]);
        if (r.Filas.Count == 0)
        {
            Vacio(t, "No hay entradas ni salidas en este mes.");
            return;
        }
        foreach (var f in r.Filas)
        {
            var row = Fila(t);
            Celda(row, 0, f.Cantidad.ToString(Es), derecha: true, negrita: true);
            Celda(row, 1, f.Evento, color: f.Evento == "ENTRADA" ? Verde : Acento, negrita: true, tamano: 7.5);
            Celda(row, 2, f.Suministro);
            Celda(row, 3, f.Fecha.ToString("dd/MM/yyyy", Es));
            Celda(row, 4, f.Destino);
        }
        var tot = t.AddRow();
        Total(tot);
        var pt = Celda(tot, 0, "");
        tot.Cells[0].MergeRight = 4;
        pt.AddFormattedText($"Entradas: {r.TotalEntradas}", TextFormat.Bold);
        pt.AddText("   ·   ");
        pt.AddFormattedText($"Salidas: {r.TotalSalidas}", TextFormat.Bold);
    }

    private static void Resumen(Section s, ReporteMensual r)
    {
        Titulo(s, "Resumen por tóner", "Stock inicial + entradas − salidas ± ajustes de conteo = stock final");

        var t = Tabla(s,
        [
            (2.0, "CÓDIGO", false), (6.4, "SUMINISTRO", false), (1.45, "INICIAL", true), (1.55, "ENTRADAS", true),
            (1.45, "SALIDAS", true), (1.45, "AJUSTES", true), (1.4, "FINAL", true), (2.3, "ESTADO", false),
        ]);
        foreach (var x in r.Resumen)
        {
            var row = Fila(t);
            var (estado, color) = x.Final <= 0 ? ("AGOTADO", Rojo) : x.Final <= x.Toner.StockMinimo ? ("BAJO MÍNIMO", Naranja) : ("OK", Verde);
            Celda(row, 0, x.Toner.Codigo, tamano: 7.5);
            Celda(row, 1, x.Toner.Nombre, tamano: 7.5);
            Celda(row, 2, x.Inicial.ToString(Es), derecha: true);
            Celda(row, 3, x.Entradas.ToString(Es), derecha: true, color: x.Entradas > 0 ? Verde : Secundario);
            Celda(row, 4, x.Salidas.ToString(Es), derecha: true, color: x.Salidas > 0 ? Acento : Secundario);
            Celda(row, 5, x.Ajustes.ToString("+0;−0;0", Es), derecha: true, color: x.Ajustes == 0 ? Secundario : Texto);
            Celda(row, 6, x.Final.ToString(Es), derecha: true, negrita: true);
            Celda(row, 7, estado, color: color, negrita: true, tamano: 7);
        }
        var tot = t.AddRow();
        Total(tot);
        Celda(tot, 0, "TOTAL", negrita: true);
        tot.Cells[0].MergeRight = 1;
        Celda(tot, 2, r.Resumen.Sum(x => x.Inicial).ToString(Es), derecha: true, negrita: true);
        Celda(tot, 3, r.Resumen.Sum(x => x.Entradas).ToString(Es), derecha: true, negrita: true);
        Celda(tot, 4, r.Resumen.Sum(x => x.Salidas).ToString(Es), derecha: true, negrita: true);
        Celda(tot, 5, r.Resumen.Sum(x => x.Ajustes).ToString("+0;−0;0", Es), derecha: true, negrita: true);
        Celda(tot, 6, r.Resumen.Sum(x => x.Final).ToString(Es), derecha: true, negrita: true);
    }

    private static void PorAgencia(Section s, ReporteMensual r)
    {
        Titulo(s, "Salidas por agencia", "Unidades entregadas a cada destino en el mes");

        var t = Tabla(s, [(6.0, "DESTINO", false), (2.0, "SALIDAS", true), (10.0, "", false)]);
        if (r.PorAgencia.Count == 0)
        {
            Vacio(t, "Sin salidas este mes.");
            return;
        }
        var max = Math.Max(1, r.PorAgencia.Max(a => a.Salidas));
        foreach (var a in r.PorAgencia)
        {
            var row = Fila(t);
            Celda(row, 0, a.Agencia);
            Celda(row, 1, a.Salidas.ToString(Es), derecha: true, negrita: true);
            Barra(row.Cells[2], 10.0, a.Salidas / (double)max);
        }
    }

    // ---------------------------------------------------------------- piezas

    private static void Estilos(Document doc)
    {
        var normal = doc.Styles[StyleNames.Normal]!;
        normal.Font.Name = Fuente;
        normal.Font.Size = 8.5;
        normal.Font.Color = Texto;
    }

    private static void Pie(Section s, ReporteMensual r)
    {
        var p = s.Footers.Primary.AddParagraph();
        p.Format.Font.Size = 7;
        p.Format.Font.Color = Secundario;
        p.Format.TabStops.AddTabStop(Unit.FromCentimeter(18), TabAlignment.Right);
        p.AddText($"CONTROL DE TONER {r.NombreMes} {r.Anio} · generado el {DateTime.Now.ToString("dd/MM/yyyy HH:mm", Es)}");
        p.AddTab();
        p.AddText("Página ");
        p.AddPageField();
        p.AddText(" de ");
        p.AddNumPagesField();
    }

    private static void Titulo(Section s, string titulo, string sub)
    {
        var p = s.AddParagraph(titulo);
        p.Format.Font.Size = 13;
        p.Format.Font.Bold = true;
        p.Format.SpaceBefore = 22;
        p.Format.KeepWithNext = true;
        p = s.AddParagraph(sub);
        p.Format.Font.Color = Secundario;
        p.Format.SpaceAfter = 8;
        p.Format.KeepWithNext = true;
    }

    private static Table Tabla(Section s, (double Ancho, string Encabezado, bool Derecha)[] columnas)
    {
        var t = s.AddTable();
        t.Borders.Visible = false;
        t.TopPadding = t.BottomPadding = Unit.FromPoint(4);
        t.LeftPadding = t.RightPadding = Unit.FromPoint(5);
        foreach (var c in columnas) t.AddColumn(Unit.FromCentimeter(c.Ancho));

        var enc = t.AddRow();
        enc.HeadingFormat = true; // se repite en cada página
        enc.Shading.Color = Fondo;
        enc.TopPadding = enc.BottomPadding = Unit.FromPoint(5);
        for (var i = 0; i < columnas.Length; i++)
            Celda(enc, i, columnas[i].Encabezado, derecha: columnas[i].Derecha, negrita: true, color: Secundario, tamano: 7);
        return t;
    }

    private static Row Fila(Table t)
    {
        var row = t.AddRow();
        row.Borders.Bottom.Visible = true;
        row.Borders.Bottom.Color = Linea;
        row.Borders.Bottom.Width = Unit.FromPoint(0.5);
        row.VerticalAlignment = VerticalAlignment.Center;
        return row;
    }

    private static void Total(Row row)
    {
        row.Shading.Color = Fondo;
        row.TopPadding = row.BottomPadding = Unit.FromPoint(5);
    }

    private static Paragraph Celda(Row row, int col, string texto, bool derecha = false, bool negrita = false, Color? color = null, double? tamano = null)
    {
        var p = row.Cells[col].AddParagraph(texto);
        if (derecha) p.Format.Alignment = ParagraphAlignment.Right;
        if (negrita) p.Format.Font.Bold = true;
        if (color is { } c) p.Format.Font.Color = c;
        if (tamano is { } t) p.Format.Font.Size = t;
        return p;
    }

    private static void Vacio(Table t, string texto)
    {
        var row = t.AddRow();
        row.Cells[0].MergeRight = t.Columns.Count - 1;
        Celda(row, 0, texto, color: Secundario).Format.Alignment = ParagraphAlignment.Center;
        row.TopPadding = row.BottomPadding = Unit.FromPoint(14);
    }

    /// <summary>Barra horizontal proporcional dentro de una celda (tabla anidada de dos columnas).</summary>
    private static void Barra(Cell celda, double anchoColumnaCm, double fraccion)
    {
        var total = anchoColumnaCm - 0.4;
        var lleno = Math.Max(0.15, total * fraccion);
        var t = celda.Elements.AddTable();
        t.Borders.Visible = false;
        t.TopPadding = t.BottomPadding = t.LeftPadding = t.RightPadding = 0;
        t.AddColumn(Unit.FromCentimeter(lleno));
        if (total - lleno > 0.01) t.AddColumn(Unit.FromCentimeter(total - lleno));
        var row = t.AddRow();
        row.Height = Unit.FromPoint(5);
        row.HeightRule = RowHeightRule.Exactly;
        row.Cells[0].Shading.Color = Acento;
        if (t.Columns.Count > 1) row.Cells[1].Shading.Color = Fondo;
    }

    private static string Capital(string s) => s.Length == 0 ? s : s[0] + s[1..].ToLower(Es);

    private static Color Rgb(byte r, byte g, byte b) => new(r, g, b);

    /// <summary>Resuelve cualquier familia a Segoe UI (o Arial) desde C:\Windows\Fonts.</summary>
    private sealed class FuentesWindows : IFontResolver
    {
        private static readonly string Carpeta = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic)
        {
            string[] candidatos = (bold, italic) switch
            {
                (true, true) => ["segoeuiz.ttf", "arialbi.ttf"],
                (true, false) => ["segoeuib.ttf", "arialbd.ttf"],
                (false, true) => ["segoeuii.ttf", "ariali.ttf"],
                _ => ["segoeui.ttf", "arial.ttf"],
            };
            var archivo = candidatos.FirstOrDefault(c => File.Exists(Path.Combine(Carpeta, c)));
            return archivo is null ? null : new FontResolverInfo(archivo);
        }

        public byte[]? GetFont(string faceName) => File.ReadAllBytes(Path.Combine(Carpeta, faceName));
    }
}
