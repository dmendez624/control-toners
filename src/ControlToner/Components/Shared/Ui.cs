using System.Globalization;
using ControlToner.Data;
using Microsoft.JSInterop;

namespace ControlToner.Components.Shared;

public static class Ui
{
    public static readonly CultureInfo Es = new("es-GT");

    public static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    public static async Task DescargarAsync(this IJSRuntime js, string nombreArchivo, byte[] contenido)
    {
        using var stream = new MemoryStream(contenido);
        using var referencia = new DotNetStreamReference(stream);
        await js.InvokeVoidAsync("ct.descargar", nombreArchivo, referencia);
    }

    public static string Fecha(DateOnly d) => d.ToString("dd/MM/yyyy", Es);

    /// <summary>"hoy", "ayer" o "lun 24 nov".</summary>
    public static string FechaCorta(DateOnly d)
    {
        var dias = Hoy.DayNumber - d.DayNumber;
        return dias switch
        {
            0 => "Hoy",
            1 => "Ayer",
            _ => d.ToString(d.Year == Hoy.Year ? "ddd d MMM" : "d MMM yyyy", Es)
        };
    }

    public static string MesAnio(int anio, int mes)
    {
        var s = new DateOnly(anio, mes, 1).ToString("MMMM yyyy", Es);
        return char.ToUpper(s[0], Es) + s[1..];
    }

    public static string NombreColor(ColorToner c) => c == ColorToner.NoAplica ? "—" : c.ToString();

    public static string Unidades(int n) => n == 1 ? "1 unidad" : $"{n} unidades";

    public static string NombreTipo(TipoMovimiento t) => t switch
    {
        TipoMovimiento.Entrada => "Entrada",
        TipoMovimiento.Salida => "Salida",
        _ => "Ajuste"
    };

    /// <summary>Búsqueda flexible: todas las palabras deben aparecer (sin tildes ni mayúsculas).</summary>
    public static bool Coincide(string? texto, params string?[] campos)
    {
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var todo = Normalizar(string.Join(' ', campos));
        return Normalizar(texto).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(todo.Contains);
    }

    private static string Normalizar(string s)
    {
        var d = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        return new string(d.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    }
}
