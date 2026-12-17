using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Godot;
using Primerjuego2D.nucleo.sistema.configuracion;

namespace Primerjuego2D.nucleo.utilidades.log;

public static class LoggerJuego
{
    public enum NivelLog : long
    {
        Trace = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        None = 4
    }

    public const string FORMATO_FECHA_LOG = "yyyy-MM-dd HH:mm:ss";

    private const int ContextWidth = 60;

    // Número de ficheros de log que se conservan; al abrir uno nuevo se borran los más antiguos.
    private const int MAX_FICHEROS_LOG = 5;

    public static NivelLog NivelLogJuego { get; set; } = Ajustes.NivelLog;

    /// <summary>
    /// Activa o desactiva la escritura en fichero. Al desactivarla se cierra el fichero abierto.
    /// </summary>
    public static bool EscribirLogEnFichero
    {
        get => _escribirLogEnFichero;
        set
        {
            lock (_bloqueoFichero)
            {
                _escribirLogEnFichero = value;
                if (!value)
                    CerrarFicheroInterno();
            }
        }
    }
    private static bool _escribirLogEnFichero = Ajustes.EscribirLogEnFichero;

    // Un fichero por sesión; se crea la primera vez que hay que escribir en él.
    private static readonly string NombreFicheroLog = $"log_{DateTime.Now:yyyyMMdd_HHmmss}.txt";

    private static readonly object _bloqueoFichero = new();

    private static StreamWriter _escritorFichero;

    private static bool _errorAlAbrirFichero = false;

    // Nivel de log de las clases marcadas con [AtributoNivelLog], por nombre de clase.
    // Se calcula una sola vez al arrancar, en lugar de inspeccionar la pila en cada mensaje.
    private static readonly Dictionary<string, NivelLog> NivelesPorClase = ObtenerNivelesPorClase();

    static LoggerJuego()
    {
        Info("Log iniciado.", "Logger");
    }

    // [CallerFilePath], [CallerMemberName] y [CallerLineNumber] los rellena el compilador con el
    // archivo, el método y la línea desde donde se llama, sin ningún coste al ejecutar.

    public static void Trace(string message, string context = "",
        [CallerFilePath] string archivo = "", [CallerMemberName] string metodo = "", [CallerLineNumber] int linea = 0)
    {
        string clase = ObtenerClase(archivo);
        if (ObtenerNivelLog(clase) > NivelLog.Trace) return;
        EscribirLog("TRAZA", message, context, "gray", archivo, metodo, linea);
    }

    public static void Info(string message, string context = "",
        [CallerFilePath] string archivo = "", [CallerMemberName] string metodo = "", [CallerLineNumber] int linea = 0)
    {
        string clase = ObtenerClase(archivo);
        if (ObtenerNivelLog(clase) > NivelLog.Info) return;
        EscribirLog("INFO", message, context, "white", archivo, metodo, linea);
    }

    public static void Warn(string message, string context = "",
        [CallerFilePath] string archivo = "", [CallerMemberName] string metodo = "", [CallerLineNumber] int linea = 0)
    {
        string clase = ObtenerClase(archivo);
        if (ObtenerNivelLog(clase) > NivelLog.Warning) return;
        EscribirLog("WARN", message, context, "yellow", archivo, metodo, linea);
    }

    public static void Error(string message, string context = "",
        [CallerFilePath] string archivo = "", [CallerMemberName] string metodo = "", [CallerLineNumber] int linea = 0)
    {
        string clase = ObtenerClase(archivo);
        if (ObtenerNivelLog(clase) > NivelLog.Error) return;
        EscribirLog("ERROR", message, context, "red", archivo, metodo, linea);
    }

    /// <summary>
    /// Cierra el fichero de log. Se llama al salir del juego.
    /// </summary>
    public static void CerrarFichero()
    {
        lock (_bloqueoFichero)
            CerrarFicheroInterno();
    }

    // ================== Internals ==================

    // En Godot cada clase está en un archivo con su mismo nombre, así que la clase se deduce del archivo.
    private static string ObtenerClase(string archivo)
    {
        return Path.GetFileNameWithoutExtension(archivo);
    }

    private static NivelLog ObtenerNivelLog(string clase)
    {
        // Si la clase no tiene [AtributoNivelLog], se usa el nivel global.
        return NivelesPorClase.TryGetValue(clase, out NivelLog nivelClase) ? nivelClase : NivelLogJuego;
    }

    private static Dictionary<string, NivelLog> ObtenerNivelesPorClase()
    {
        Dictionary<string, NivelLog> niveles = [];

        foreach (Type tipo in typeof(LoggerJuego).Assembly.GetTypes())
        {
            // inherit: true para que las clases hijas usen el nivel de su clase padre.
            AtributoNivelLog atributo = tipo.GetCustomAttribute<AtributoNivelLog>(inherit: true);
            if (atributo != null)
                niveles[tipo.Name] = atributo.NivelLog;
        }

        return niveles;
    }

    public static void EscribirLog(string level, string message, string context, string color = "white",
        [CallerFilePath] string archivo = "", [CallerMemberName] string metodo = "", [CallerLineNumber] int linea = 0)
    {
        if (string.IsNullOrEmpty(context))
            context = $"{ObtenerClase(archivo)}.{metodo}:{linea}";

        string mensajeLog = FormatearMensajeLog(level, context, message);

        // Muestra en consola con color
        GD.PrintRich($"[color={color}]{mensajeLog}[/color]");

        // El fichero no lleva color.
        EscribirEnFichero(mensajeLog);
    }

    private static void EscribirEnFichero(string mensajeLog)
    {
        // Se puede loguear desde varios hilos; el bloqueo evita que dos escrituras se mezclen.
        lock (_bloqueoFichero)
        {
            if (!_escribirLogEnFichero)
                return;

            _escritorFichero ??= AbrirFichero();
            _escritorFichero?.WriteLine(mensajeLog);
        }
    }

    private static StreamWriter AbrirFichero()
    {
        // Si ya falló una vez, no lo reintentamos en cada línea.
        if (_errorAlAbrirFichero)
            return null;

        try
        {
            Directory.CreateDirectory(Ajustes.RutaLogs);
            BorrarFicherosAntiguos();

            string rutaFichero = Path.Combine(Ajustes.RutaLogs, NombreFicheroLog);

            // AutoFlush: cada línea llega al disco al momento, así no se pierde nada si el juego se cierra de golpe.
            return new StreamWriter(rutaFichero, append: true, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true
            };
        }
        catch (Exception e)
        {
            _errorAlAbrirFichero = true;
            // GD.PrintErr en lugar de LoggerJuego.Error para no volver a entrar aquí.
            GD.PrintErr($"No se pudo abrir el fichero de log: {e.Message}");
            return null;
        }
    }

    private static void BorrarFicherosAntiguos()
    {
        // El nombre lleva la fecha (log_AAAAMMDD_HHMMSS), así que ordenar por nombre es ordenar por antigüedad.
        // Se dejan MAX_FICHEROS_LOG - 1 porque a continuación se crea el de esta sesión.
        IEnumerable<FileInfo> ficherosAntiguos = new DirectoryInfo(Ajustes.RutaLogs)
            .GetFiles("log_*.txt")
            .Where(fichero => fichero.Name != NombreFicheroLog)
            .OrderByDescending(fichero => fichero.Name)
            .Skip(MAX_FICHEROS_LOG - 1);

        foreach (FileInfo fichero in ficherosAntiguos)
            fichero.Delete();
    }

    private static void CerrarFicheroInterno()
    {
        _escritorFichero?.Dispose();
        _escritorFichero = null;
    }

    private static string FormatearMensajeLog(string level, string context, string message)
    {
        string time = DateTime.Now.ToString(FORMATO_FECHA_LOG);

        string padingLevel = new string(' ', 5 - level.Length);

        // Base del mensaje
        string mensajeBase = $"{time} [{level}]{padingLevel} [{context}]: ";

        // Calculamos el ancho total deseado
        int widthContext = ContextWidth - mensajeBase.Length;

        // Creamos la variable para el padding (solo espacios)
        string padingMensaje = new string(' ', Math.Max(widthContext, 0));

        // Retornamos el mensaje final
        return $"{mensajeBase}{padingMensaje}{message}";
    }
}
