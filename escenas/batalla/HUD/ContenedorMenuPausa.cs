using System.Collections.Generic;
using Godot;
using Primerjuego2D.escenas.ui.controles;
using Primerjuego2D.escenas.ui.menu;
using Primerjuego2D.nucleo.utilidades;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas.batalla.HUD;

public partial class ContenedorMenuPausa : ContenedorMenu
{
    public ButtonPersonalizado ButtonRenaudar;
    public ButtonPersonalizado ButtonAjustes;
    public ButtonPersonalizado ButtonSalir;

    public override void _Ready()
    {
        ButtonRenaudar = GetNode<ButtonPersonalizado>("%ButtonRenaudar");
        ButtonAjustes = GetNode<ButtonPersonalizado>("%ButtonAjustes");
        ButtonSalir = GetNode<ButtonPersonalizado>("%ButtonSalir");

        base._Ready();

        LoggerJuego.Trace(this.Name + " Ready.");
    }

    // Atrás (Escape o B) y Pausa (Escape o Start) reanudan la partida.
    public override void AlPulsarAtras()
    {
        UtilidadesNodos.PulsarBoton(ButtonRenaudar);
    }

    public override bool AlPulsarPausa()
    {
        UtilidadesNodos.PulsarBoton(ButtonRenaudar);
        return true;
    }

    public override List<Control> ObtenerElementosConFoco()
    {
        return [ButtonRenaudar, ButtonAjustes, ButtonSalir];
    }

    public override Control ObtenerPrimerElementoConFoco()
    {
        return ButtonRenaudar;
    }
}
