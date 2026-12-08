using ClosedXML.Excel;

namespace ControlToner.Services;

public sealed class LineaPedido(StockItem item)
{
    public StockItem Item { get; } = item;
    public int Sugerida { get; } = item.CantidadSugerida;
    public int Cantidad { get; set; } = item.CantidadSugerida;
}

public class PedidoService(InventarioService inventario)
{
    /// <summary>Todos los tóner activos; los que están en o bajo el mínimo traen la cantidad sugerida.</summary>
    public async Task<List<LineaPedido>> SugerirAsync()
    {
        var stock = await inventario.ObtenerStockAsync();
        return stock
            .OrderByDescending(s => s.RequierePedido)
            .ThenBy(s => s.Estado == EstadoStock.Agotado ? 0 : 1)
            .ThenBy(s => s.Toner.Nombre)
            .Select(s => new LineaPedido(s))
            .ToList();
    }

    public static string NombreArchivo(DateOnly fecha) => $"Pedido_Toner_{fecha:yyyy-MM-dd}.xlsx";

    /// <summary>
    /// Formato exacto del pedido (lo pide así Compras):
    /// una sola hoja desde A1, sin títulos; fila 1 = «Suministro» | «Cantidad» con relleno amarillo #FFFF00 y negrita negra;
    /// una fila por tóner con cantidad &gt; 0 (A = descripción para pedido a la izquierda, B = cantidad centrada);
    /// bordes finos negros en toda la tabla; columna A ancha y B angosta.
    /// </summary>
    public byte[] ExportarExcel(IEnumerable<LineaPedido> lineas)
    {
        var datos = lineas.Where(l => l.Cantidad > 0).ToList();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Hoja1");

        ws.Cell(1, 1).Value = "Suministro";
        ws.Cell(1, 2).Value = "Cantidad";
        var encabezado = ws.Range(1, 1, 1, 2);
        encabezado.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFF00");
        encabezado.Style.Font.Bold = true;
        encabezado.Style.Font.FontColor = XLColor.Black;

        for (var i = 0; i < datos.Count; i++)
        {
            ws.Cell(i + 2, 1).Value = datos[i].Item.Toner.DescripcionPedido;
            ws.Cell(i + 2, 2).Value = datos[i].Cantidad;
        }

        var tabla = ws.Range(1, 1, datos.Count + 1, 2);
        tabla.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tabla.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        tabla.Style.Border.OutsideBorderColor = XLColor.Black;
        tabla.Style.Border.InsideBorderColor = XLColor.Black;
        ws.Range(1, 1, datos.Count + 1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        ws.Range(1, 2, datos.Count + 1, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        // A: lo bastante ancha para leer la descripción completa (con un margen); B: angosta.
        var largo = datos.Select(d => d.Item.Toner.DescripcionPedido.Length).DefaultIfEmpty(0).Append("Suministro".Length).Max();
        ws.Column(1).Width = Math.Clamp(largo * 1.1 + 2, 30, 120);
        ws.Column(2).Width = 12;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
