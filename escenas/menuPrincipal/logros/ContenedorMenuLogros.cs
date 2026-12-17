using System.Collections.Generic;
using System.Linq;
using Godot;
using Primerjuego2D.escenas.sistema.logros;
using Primerjuego2D.escenas.ui.controles;
using Primerjuego2D.escenas.ui.menu;
using Primerjuego2D.nucleo.sistema.logros;
using Primerjuego2D.nucleo.utilidades;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas.menuPrincipal.logros;

public partial class ContenedorMenuLogros : ContenedorMenu
{
    [Export] public PackedScene ContenedorLogroUnicoScene;
    [Export] public PackedScene ContenedorLogroContadorScene;

    private ContenedorLogro _PrimerLogroLista;

    private List<ContenedorLogro> _ListaContenedoresLogros = [];

    private ScrollContainer _ScrollContainer;
    private VBoxContainer _VBoxContainerLogros;
    private ButtonPersonalizado _ButtonAtras;

    public override void _Ready()
    {
        UtilidadesNodos.ComprobarExportAsignado(this, ContenedorLogroUnicoScene);
        UtilidadesNodos.ComprobarExportAsignado(this, ContenedorLogroContadorScene);

        _ScrollContainer = GetNode<ScrollContainer>("%ScrollContainer");
        _VBoxContainerLogros = GetNode<VBoxContainer>("%VBoxContainerLogros");
        _ButtonAtras = GetNode<ButtonPersonalizado>("%ButtonAtras");

        base._Ready();

        LoggerJuego.Trace(this.Name + " Ready.");
    }

    public override void OnMenuVisible()
    {
        base.OnMenuVisible();

        CargarLogros();
        CallDeferred(nameof(ReiniciarScroll));
    }

    public void CargarLogros()
    {
        if (Global.PerfilActivo == null)
            return;

        LimpiarListaLogros();

        IEnumerable<Logro> logros = Global.PerfilActivo.Logros.ToList();
        logros = logros.OrderBy(l => !l.Desbloqueado);

        ContenedorLogro contenedorLogroAnterior = null;
        foreach (Logro logro in logros)
        {
            ContenedorLogro contenedorLogro = logro switch
            {
                LogroUnico => ContenedorLogroUnicoScene.Instantiate<ContenedorLogroUnico>(),
                LogroContador => ContenedorLogroContadorScene.Instantiate<ContenedorLogroContador>(),
                _ => null
            };

            if (contenedorLogro == null)
                continue;

            contenedorLogro.Inicializar(logro);
            _VBoxContainerLogros.AddChild(contenedorLogro);
            _ListaContenedoresLogros.Add(contenedorLogro);

            if (this._PrimerLogroLista == null)
            {
                this._PrimerLogroLista = contenedorLogro;
                CambiarFocoButtonAtrasAUltimoContenedorLogroFocused(contenedorLogro);
            }

            contenedorLogro.FocusEntered += OnLogroFocusEntered;

            EnlazarFoco(contenedorLogro, contenedorLogroAnterior);
            contenedorLogroAnterior = contenedorLogro;

            ConfigurarElementoConFoco(contenedorLogro);
        }

        if (contenedorLogroAnterior != null)
        {
            contenedorLogroAnterior.FocusNeighborBottom = contenedorLogroAnterior.GetPathTo(this._ButtonAtras);
            this._ButtonAtras.FocusNeighborTop = this._ButtonAtras.GetPathTo(contenedorLogroAnterior);
        }
    }

    private void OnLogroFocusEntered()
    {
        var logro = (ContenedorLogro)GetViewport().GuiGetFocusOwner();
        CambiarFocoButtonAtrasAUltimoContenedorLogroFocused(logro);
    }

    private void LimpiarListaLogros()
    {
        // Limpiamos referencias internas
        _PrimerLogroLista = null;
        UltimoElementoConFoco = null;

        _ListaContenedoresLogros?.Clear();

        // Borramos hijos de VBox
        UtilidadesNodos.BorrarHijos(_VBoxContainerLogros);
    }

    private void ReiniciarScroll() => _ScrollContainer.ScrollVertical = 0;

    private void EnlazarFoco(ContenedorLogro actual, ContenedorLogro anterior)
    {
        if (anterior == null)
            return;

        actual.FocusNeighborTop = actual.GetPathTo(anterior);
        actual.FocusNeighborLeft = actual.GetPathTo(this._ButtonAtras);
        anterior.FocusNeighborBottom = anterior.GetPathTo(actual);
    }

    private void CambiarFocoButtonAtrasAUltimoContenedorLogroFocused(ContenedorLogro contenedorLogro)
    {
        this._ButtonAtras.FocusNeighborRight = this._ButtonAtras.GetPathTo(contenedorLogro);
    }

    protected override Button ObtenerBotonAtras() => _ButtonAtras;

    public override Control ObtenerPrimerElementoConFoco()
    {
        return this._PrimerLogroLista != null ? _PrimerLogroLista : this._ButtonAtras;
    }

    public override List<Control> ObtenerElementosConFoco()
    {
        List<Control> elementos = [];

        elementos.AddRange(_ListaContenedoresLogros);
        elementos.Add(this._ButtonAtras);

        return elementos;
    }
}
