using System.Collections.Generic;
using Godot;
using Primerjuego2D.nucleo.constantes;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas.ui.menu;

/// <summary>
/// Pila de los menús visibles. El último que se ha mostrado es el que está "encima" y es el único
/// que recibe Atrás (ui_cancel) y Pausa. Así cada menú no tiene que vigilar el Escape por su cuenta
/// ni competir con los demás por el mismo evento.
/// Los menús se apuntan y se quitan solos al mostrarse u ocultarse (ver ContenedorMenu).
/// </summary>
public partial class GestorMenus : Node
{
    private readonly List<ContenedorMenu> _pila = [];

    /// <summary>
    /// Menú que está encima de todos, o null si no hay ninguno visible.
    /// </summary>
    public ContenedorMenu MenuActual => _pila.Count > 0 ? _pila[^1] : null;

    public void Registrar(ContenedorMenu menu)
    {
        // Si ya estaba en la pila, lo subimos arriba del todo.
        _pila.Remove(menu);
        _pila.Add(menu);

        LoggerJuego.Trace($"Menú actual: '{menu.Name}'.");
    }

    public void Quitar(ContenedorMenu menu)
    {
        if (_pila.Remove(menu))
            LoggerJuego.Trace($"Menú '{menu.Name}' quitado. Menú actual: '{MenuActual?.Name}'.");
    }

    // _UnhandledInput: recibimos el evento solo si ningún control de la interfaz lo ha usado antes
    // (por ejemplo, un desplegable abierto que se cierra con Escape).
    public override void _UnhandledInput(InputEvent @event)
    {
        ContenedorMenu menu = MenuActual;
        if (menu == null)
            return;

        if (@event.IsActionPressed(ConstantesAcciones.UI_ATRAS))
        {
            menu.AlPulsarAtras();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(ConstantesAcciones.PAUSA))
        {
            if (menu.AlPulsarPausa())
                GetViewport().SetInputAsHandled();
        }
    }
}
