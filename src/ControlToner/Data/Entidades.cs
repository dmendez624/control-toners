using System.ComponentModel.DataAnnotations;

namespace ControlToner.Data;

public enum ColorToner { Negro, Cian, Magenta, Amarillo, NoAplica }

public enum TipoSuministro { Toner, Cartucho, Cinta }

public enum TipoMovimiento { Entrada, Salida, Ajuste }

public class Toner
{
    public int Id { get; set; }

    /// <summary>Código del fabricante, ej. W1510A. Único.</summary>
    [MaxLength(30)] public string Codigo { get; set; } = "";

    /// <summary>Modelo comercial, ej. 151A.</summary>
    [MaxLength(30)] public string Modelo { get; set; } = "";

    [MaxLength(30)] public string Marca { get; set; } = "HP";

    public ColorToner Color { get; set; } = ColorToner.Negro;

    public TipoSuministro Tipo { get; set; } = TipoSuministro.Cartucho;

    /// <summary>Nombre corto en MAYÚSCULAS; es el que aparece en el reporte mensual (columna SUMINISTRO).</summary>
    [MaxLength(120)] public string Nombre { get; set; } = "";

    [MaxLength(500)] public string ImpresorasCompatibles { get; set; } = "";

    /// <summary>Nombre largo que se usa en el Excel de pedido (columna Suministro).</summary>
    [MaxLength(200)] public string DescripcionPedido { get; set; } = "";

    public int StockMinimo { get; set; }

    public int StockObjetivo { get; set; }

    public bool Activo { get; set; } = true;

    public List<Movimiento> Movimientos { get; set; } = [];
}

public class Agencia
{
    public int Id { get; set; }

    [MaxLength(100)] public string Nombre { get; set; } = "";

    [MaxLength(100)] public string? Region { get; set; }

    public bool Activa { get; set; } = true;
}

public class Movimiento
{
    public int Id { get; set; }

    public DateOnly Fecha { get; set; }

    public TipoMovimiento Tipo { get; set; }

    public int TonerId { get; set; }
    public Toner Toner { get; set; } = null!;

    /// <summary>Positiva en Entrada/Salida; en Ajuste lleva signo (+ sobrante, − faltante).</summary>
    public int Cantidad { get; set; }

    /// <summary>Obligatoria en salidas. En entradas es CENTRAL.</summary>
    public int? AgenciaId { get; set; }
    public Agencia? Agencia { get; set; }

    /// <summary>Nº de pedido, factura, etc.</summary>
    [MaxLength(100)] public string? Referencia { get; set; }

    [MaxLength(500)] public string? Observacion { get; set; }

    public int? ConteoId { get; set; }
    public ConteoFisico? Conteo { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.Now;

    /// <summary>Efecto sobre el stock (+/−).</summary>
    public int Efecto => Tipo switch
    {
        TipoMovimiento.Entrada => Cantidad,
        TipoMovimiento.Salida => -Cantidad,
        _ => Cantidad
    };
}

public class ConteoFisico
{
    public int Id { get; set; }

    public DateOnly Fecha { get; set; }

    [MaxLength(500)] public string? Observacion { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.Now;

    public List<ConteoDetalle> Detalles { get; set; } = [];
}

public class ConteoDetalle
{
    public int Id { get; set; }

    public int ConteoId { get; set; }
    public ConteoFisico Conteo { get; set; } = null!;

    public int TonerId { get; set; }
    public Toner Toner { get; set; } = null!;

    public int StockSistema { get; set; }

    public int StockContado { get; set; }

    public int Diferencia => StockContado - StockSistema;
}
