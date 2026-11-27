namespace ControlToner.Services;

/// <summary>
/// Avisa a los componentes abiertos (p. ej. el contador de alertas del menú) que el inventario cambió.
/// Singleton: la app es de un solo usuario.
/// </summary>
public class EventosInventario
{
    public event Action? Cambio;

    public void NotificarCambio() => Cambio?.Invoke();
}
