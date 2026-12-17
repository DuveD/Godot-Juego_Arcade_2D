using System;
using System.Threading.Tasks;
using Godot;
using Primerjuego2D.escenas.sistema;
using Primerjuego2D.escenas.sistema.audio;
using Primerjuego2D.escenas.sistema.logros;
using Primerjuego2D.escenas.ui.menu;
using Primerjuego2D.escenas.ui.overlays;
using Primerjuego2D.nucleo.localizacion;
using Primerjuego2D.nucleo.sistema.configuracion;
using Primerjuego2D.nucleo.sistema.logros;
using Primerjuego2D.nucleo.sistema.perfil;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas;

public partial class Global : Node
{
    [Signal]
    public delegate void OnCambioPerfilActivoEventHandler();

    [Signal]
    public delegate void OnNavegacionTecladoCambiadoEventHandler(bool nuevoValor);

    public static bool NavegacionTeclado
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Instancia.EmitSignal(SignalName.OnNavegacionTecladoCambiado, value);
            }
        }
    }

    public static Global Instancia;

    // Estado del guardado en segundo plano del perfil activo (ver GuardarPerfilActivo).
    private static bool _escribiendoPerfil = false;
    private static string _idPerfilPendienteDeGuardar;
    private static ConfigFile _archivoPerfilPendienteDeGuardar;
    private static Task _escrituraPerfilEnCurso = Task.CompletedTask;

    // Tiempo máximo que se espera a un guardado pendiente al cerrar, para que el juego no se quede colgado si falla.
    private const int ESPERA_MAXIMA_GUARDADO_AL_SALIR_MS = 5000;

    private static bool _saliendo = false;

    private GestorColor _gestorColor;
    public static GestorColor GestorColor => Global.Instancia._gestorColor;

    private GestorAudio _gestorAudio;
    public static GestorAudio GestorAudio => Global.Instancia._gestorAudio;

    private GestorEfectosAudio _gestorEfectosAudio;
    public static GestorEfectosAudio GestorEfectosAudio => Global.Instancia._gestorEfectosAudio;

    private GestorNotificacionLogros _gestorNotificacionLogros;
    public static GestorNotificacionLogros GestorNotificacionLogros => Global.Instancia._gestorNotificacionLogros;

    private Perfil _perfilActivo;
    public static Perfil PerfilActivo => Global.Instancia._perfilActivo;

    private IndicadorCarga _indicadorCarga;
    public static IndicadorCarga IndicadorCarga => Global.Instancia._indicadorCarga;

    private IndicadorGuardado _indicadorGuardado;
    public static IndicadorGuardado IndicadorGuardado => Global.Instancia._indicadorGuardado;

    private GestorMenus _gestorMenus;
    public static GestorMenus GestorMenus => Global.Instancia._gestorMenus;

    public Global()
    {
        Global.Instancia = this;
        Ajustes.CargarAjustes();
    }

    public override void _Ready()
    {
        // Desactivamos el cierre automático: al cerrar la ventana Godot nos avisa (NotificationWMCloseRequest)
        // y somos nosotros quienes salimos, después de terminar los guardados pendientes.
        GetTree().AutoAcceptQuit = false;

        // Informar idioma.
        Idioma idioma = Ajustes.Idioma;
        GestorIdioma.CambiarIdioma(idioma);

        _gestorColor = GetNode<GestorColor>("GestorColor");
        _gestorAudio = GetNode<GestorAudio>("GestorAudio");
        _gestorEfectosAudio = GetNode<GestorEfectosAudio>("GestorEfectosAudio");
        _gestorNotificacionLogros = GetNode<GestorNotificacionLogros>("GestorNotificacionLogros");
        _indicadorCarga = GetNode<IndicadorCarga>("IndicadorCarga");
        _indicadorGuardado = GetNode<IndicadorGuardado>("IndicadorGuardado");
        _gestorMenus = GetNode<GestorMenus>("GestorMenus");

        // Mostramos colisiones.
        bool verColisiones = Ajustes.VerColisiones;
        GetTree().DebugCollisionsHint = verColisiones;

        CargarPerfilActivo();

        NavegacionTeclado = false;

        ConfigurarGestorNotificacionLogros();

        LoggerJuego.Trace(this.Name + " Ready.");
    }

    public override void _Notification(int what)
    {
        // El jugador ha cerrado la ventana (la X, Alt+F4...).
        if (what == NotificationWMCloseRequest)
            SalirDelJuego();
    }

    /// <summary>
    /// Cierra el juego esperando antes a que terminen los guardados pendientes.
    /// Es la única forma de salir: no se debe llamar a GetTree().Quit() directamente.
    /// </summary>
    public static async void SalirDelJuego()
    {
        // Evita salir dos veces si llegan varias peticiones de cierre.
        if (_saliendo)
            return;

        _saliendo = true;

        if (!_escrituraPerfilEnCurso.IsCompleted)
        {
            LoggerJuego.Info("Esperando a que termine el guardado pendiente antes de salir.");

            Task esperaMaxima = Task.Delay(ESPERA_MAXIMA_GUARDADO_AL_SALIR_MS);
            Task primeraEnTerminar = await Task.WhenAny(_escrituraPerfilEnCurso, esperaMaxima);

            if (primeraEnTerminar == esperaMaxima)
                LoggerJuego.Error("El guardado pendiente no terminó a tiempo; se sale igualmente.");
        }

        LoggerJuego.Info("Saliendo del juego.");
        Global.Instancia.GetTree().Quit();
    }

    public override void _ExitTree()
    {
        // Al salir del juego cerramos el fichero de log. Si después se escribe alguna línea más, se vuelve a abrir
        // en modo añadir; como se escribe con AutoFlush, no se pierde nada aunque quede abierto al terminar.
        LoggerJuego.CerrarFichero();
    }

    private void ConfigurarGestorNotificacionLogros()
    {
        GestorLogros.LogrosDesbloqueados += GestorNotificacionLogros.MostrarLogros;
    }

    private async void CargarPerfilActivo()
    {
        if (String.IsNullOrWhiteSpace(Ajustes.IdPerfilActivo))
        {
            LoggerJuego.Info("No hay perfil activo configurado en ajustes.");
            return;
        }

        IndicadorCarga.Mostrar();

        // Esperamos un frame para que el indicador se dibuje antes de empezar a trabajar.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // La lectura se hace en segundo plano; el perfil que devuelve es un objeto nuevo
        // que nadie más usa hasta que volvemos al hilo principal.
        string idPerfilActivo = Ajustes.IdPerfilActivo;
        Perfil perfilActivo = await Task.Run(() => GestorPerfiles.CargarPerfil(idPerfilActivo));

        if (perfilActivo != null)
        {
            Global.Instancia._perfilActivo = perfilActivo;
            LoggerJuego.Info($"Perfil '{Ajustes.IdPerfilActivo}' activo cargado.");
            Global.Instancia.EmitSignal(SignalName.OnCambioPerfilActivo);
        }
        else
        {
            LoggerJuego.Warn($"No se pudo cargar el perfil ({Ajustes.IdPerfilActivo}) activo configurado en ajustes.");
        }

        IndicadorCarga.Esconder();
    }

    public static async void CambiarPerfilActivo(Perfil perfil)
    {
        Global.Instancia._perfilActivo = perfil;

        // El id se cambia en memoria al momento, porque los menús lo leen enseguida;
        // la escritura en disco se hace con el indicador de guardado ya visible.
        Ajustes.CambiarSinGuardar(() => Ajustes.IdPerfilActivo = perfil?.Id);

        Global.Instancia.EmitSignal(SignalName.OnCambioPerfilActivo);

        IndicadorGuardado.Mostrar();

        await Global.Instancia.ToSignal(Global.Instancia.GetTree(), SceneTree.SignalName.ProcessFrame);

        Ajustes.Guardar();

        IndicadorGuardado.Esconder();
    }

    /// <summary>
    /// Guarda el perfil activo en segundo plano, con el patrón habitual en juegos grandes:
    /// 1. Se copian los datos en el hilo principal.
    /// 2. Un hilo de fondo escribe esa copia, sin bloquear el juego.
    /// 3. Solo hay un escritor a la vez; si llegan peticiones mientras escribe, al terminar escribe solo la más reciente.
    /// </summary>
    public static void GuardarPerfilActivo()
    {
        Perfil perfil = Global.PerfilActivo;
        if (perfil == null)
            return;

        // 1. Copia en el hilo principal: el hilo de fondo solo escribe esta copia,
        //    así nunca lee el perfil mientras el juego lo sigue modificando.
        //    Si había otra copia esperando, esta la sustituye porque es más reciente.
        _idPerfilPendienteDeGuardar = perfil.Id;
        _archivoPerfilPendienteDeGuardar = GestorPerfiles.CrearArchivoPerfil(perfil);

        // 3. Un único escritor: si ya se está escribiendo, él recogerá esta copia al terminar.
        if (_escribiendoPerfil)
            return;

        // Guardamos la tarea para que SalirDelJuego pueda esperar a que termine.
        _escrituraPerfilEnCurso = EscribirPerfilesPendientes();
    }

    private static async Task EscribirPerfilesPendientes()
    {
        _escribiendoPerfil = true;
        IndicadorGuardado.Mostrar();

        // 2. Escritura en segundo plano. Después de cada await seguimos en el hilo principal
        //    (Godot lo garantiza), así que estas variables solo se tocan desde él y no hace falta lock.
        while (_archivoPerfilPendienteDeGuardar != null)
        {
            string idPerfil = _idPerfilPendienteDeGuardar;
            ConfigFile archivoPerfil = _archivoPerfilPendienteDeGuardar;
            _archivoPerfilPendienteDeGuardar = null;

            await Task.Run(() => GestorPerfiles.GuardarArchivoPerfil(idPerfil, archivoPerfil));
        }

        _escribiendoPerfil = false;
        IndicadorGuardado.Esconder();
    }
}
