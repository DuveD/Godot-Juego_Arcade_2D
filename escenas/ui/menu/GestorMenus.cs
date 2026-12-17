using System.Collections.Generic;
using Godot;
using Primerjuego2D.nucleo.constantes;
using Primerjuego2D.nucleo.utilidades;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas.ui.menu;

/// <summary>
/// Gestiona la entrada de los menús en un único sitio:
/// - Pila de los menús visibles. El último que se ha mostrado es el que está "encima" y es el único
///   que recibe Atrás (ui_cancel) y Pausa. Así cada menú no tiene que vigilar el Escape por su cuenta
///   ni competir con los demás por el mismo evento.
///   Los menús se apuntan y se quitan solos al mostrarse u ocultarse (ver ContenedorMenu).
/// - Detección de si el jugador usa teclado o mando (navegación por foco) o ratón.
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

    // ================= DISPOSITIVO DE ENTRADA =================
    // Se detecta aquí, una sola vez para todo el juego, si el jugador usa teclado o mando (navegación por foco)
    // o ratón. Global emite la señal OnNavegacionTecladoCambiado y cada menú visible se adapta.

    public override void _Input(InputEvent @event)
    {
        if (EsTeclaOMando(@event))
        {
            if (Global.NavegacionTeclado)
                return;

            Global.NavegacionTeclado = true;

            // Si ningún control tenía el foco, esta primera pulsación solo "despierta" la navegación:
            // damos el foco al menú actual y no dejamos pasar el evento, para que no mueva ni pulse nada todavía.
            // Atrás sí lo dejamos pasar, para que el menú lo reciba.
            bool sinFoco = GetViewport().GuiGetFocusOwner() == null;
            if (MenuActual != null && sinFoco && !@event.IsActionPressed(ConstantesAcciones.UI_ATRAS))
            {
                MenuActual.GrabFocusUltimoElementoConFoco();
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouse eventoRaton)
        {
            Global.NavegacionTeclado = false;

            // En un clic (no al mover el ratón), quitamos el foco si se hace fuera del control que lo tiene,
            // por ejemplo para dejar de escribir en un LineEdit.
            if (!UtilidadesControles.IsMouseMovementEvent(eventoRaton))
                QuitarFocoSiClicFuera(eventoRaton);
        }
    }

    private static bool EsTeclaOMando(InputEvent @event)
    {
        return @event is InputEventKey { Pressed: true }
            || @event is InputEventJoypadButton { Pressed: true }
            || @event is InputEventJoypadMotion movimiento && Mathf.Abs(movimiento.AxisValue) > 0.5f;
    }

    private void QuitarFocoSiClicFuera(InputEventMouse eventoRaton)
    {
        Control focoActual = GetViewport().GuiGetFocusOwner();
        if (focoActual == null)
            return;

        if (!focoActual.GetGlobalRect().HasPoint(eventoRaton.GlobalPosition))
        {
            GetViewport().GuiReleaseFocus();
            LoggerJuego.Trace($"Foco quitado a '{focoActual.Name}' por clic fuera.");
        }
    }

    // ================= ATRÁS Y PAUSA =================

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
