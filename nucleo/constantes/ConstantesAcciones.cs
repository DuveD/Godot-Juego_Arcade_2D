
namespace Primerjuego2D.nucleo.constantes;

/// <summary>
/// Nombres de las acciones del Input Map. Se nombran por lo que hacen, no por la tecla:
/// así una misma acción puede tener teclado y mando, y cambiar las teclas no obliga a tocar el código.
/// </summary>
public static class ConstantesAcciones
{
    // ================= JUEGO (definidas en el Input Map del proyecto) =================

    public const string MOVER_ARRIBA = "mover_arriba";

    public const string MOVER_ABAJO = "mover_abajo";

    public const string MOVER_IZQUIERDA = "mover_izquierda";

    public const string MOVER_DERECHA = "mover_derecha";

    public const string PAUSA = "pausa";

    // ================= INTERFAZ (acciones que trae Godot) =================
    // Las direcciones ya incluyen mando por defecto; a ui_accept (A) y ui_cancel (B) se les ha añadido en el Input Map del proyecto.

    public const string UI_ARRIBA = "ui_up";

    public const string UI_ABAJO = "ui_down";

    // Escape en teclado, botón B (o equivalente) en mando.
    public const string UI_ATRAS = "ui_cancel";
}
