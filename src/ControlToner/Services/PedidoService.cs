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

    /// <summary>Formato de pedido: Suministro | Cantidad (solo líneas con cantidad &gt; 0).</summary>
    public byte[] ExportarExcel(IEnumerable<LineaPedido> lineas)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Hoja1");
        ws.Cell(1, 1).Value = "Suministro";
        ws.Cell(1, 2).Value = "Cantidad";
        var fila = 2;
        foreach (var l in lineas.Where(l => l.Cantidad > 0))
        {
            ws.Cell(fila, 1).Value = l.Item.Toner.DescripcionPedido;
            ws.Cell(fila, 2).Value = l.Cantidad;
            fila++;
        }
        ReporteService.EstiloTabla(ws.Range(1, 1, Math.Max(1, fila - 1), 2));
        ws.Column(2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
