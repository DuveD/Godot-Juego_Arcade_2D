using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Primerjuego2D.escenas.entidades.enemigo;
using Primerjuego2D.escenas.objetos.modelos;
using Primerjuego2D.nucleo.constantes;
using Primerjuego2D.nucleo.entidades.atributo;
using Primerjuego2D.nucleo.utilidades;
using Primerjuego2D.nucleo.utilidades.log;

namespace Primerjuego2D.escenas.entidades.jugador;

public partial class Jugador : CharacterBody2D
{
    public const string ANIMATION_UP = "up";

    public const string ANIMATION_WALK = "walk";

    #region Señales
    // Señal "MuerteJugador" para indicar colisión con el jugador.
    [Signal]
    public delegate void MuerteJugadorEventHandler();

    [Signal]
    public delegate void AnimacionMuerteJugadorTerminadaEventHandler();

    [Signal]
    public delegate void CambioVidaEventHandler(int vida);
    #endregion

    private CollisionShape2D CollisionShape2D;

    public AnimatedSprite2D AnimatedSprite2D;

    private CpuParticles2D ExplosionMuerte;

    private Vector2 TamanoPantalla => UtilidadesPantalla.ObtenerTamanoPantalla(this);

    private readonly List<PowerUp> _PowerUpsActivos = [];
    public IReadOnlyList<PowerUp> PowerUpsActivos => _PowerUpsActivos;

    private IEnumerable<ModificadorAtributo<T>> ObtenerModificadores<T>(Atributo<T> atributo)
    {
        // Devuelve todos los modificadores de los powerups que afecten a este atributo.
        return _PowerUpsActivos
            .SelectMany(p => p.ObtenerModificadoresAtributos<T>())
            .Where(m => m.NombreAtributo == atributo.Nombre);
    }

    #region Atributos
    [Export]
    public int VelocidadBase { get; set; } = 400; // Velocidad de movimiento del jugador (pixels/sec).

    public Atributo<long> Velocidad { get; }

    public Atributo<bool> Invulnerable { get; }

    [Export]
    public int VidaMaxima { get; set; } = 3;

    public int Vida
    {
        get;
        set
        {
            if (value == field)
                return;

            if (Invulnerable.Valor && value < field)
            {
                LoggerJuego.Warn("Se ha intentado quitar vida al jugador mientras era invulnerable: Nueva cantidad: " + value + ", cantidad actual: " + field);
                return;
            }

            if (value > VidaMaxima)
            {
                field = VidaMaxima;
                LoggerJuego.Info("El jugador no puede tener más de " + VidaMaxima + " puntos de vida.");
            }
            else if (value < 0)
            {
                field = 0;
                LoggerJuego.Info("Los puntos de vida del jugador no puede ser menor a 0.");
            }
            else
            {
                field = value;
                LoggerJuego.Info("Nueva vida del jugador: " + field);
            }

            EmitSignal(SignalName.CambioVida, field);

            if (field <= 0)
                Morir();
        }
    }
    #endregion

    public bool Muerto { get; private set; } = false;

    public Jugador()
    {
        Velocidad = new Atributo<long>(nameof(Velocidad), VelocidadBase, () => ObtenerModificadores(Velocidad));
        Invulnerable = new Atributo<bool>(nameof(Invulnerable), false, () => ObtenerModificadores(Invulnerable));
    }

    // Se llama cuando el nodo entra por primera vez en el árbol de escenas.
    public override void _Ready()
    {
        LoggerJuego.Trace(this.Name + " Ready.");

        // Los valores del inspector se aplican después del constructor, así que la base se informa aquí.
        this.Velocidad.ValorBase = this.VelocidadBase;

        this.CollisionShape2D = GetNode<CollisionShape2D>("HitBox/HitBoxCollisionShape2D");
        this.AnimatedSprite2D = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
        this.ExplosionMuerte = GetNode<CpuParticles2D>("ExplosionMuerte");

        UtilidadesNodos2D.AjustarZIndexNodo(this, ConstantesZIndex.JUGADOR);

        // Oculatamos el sprite al inicio de la partida.
        this.Hide();

        this.CollisionShape2D.SetDeferred(CollisionShape2D.PropertyName.Disabled, true);
    }

    // Se llama en cada fotograma. 'delta' es el tiempo transcurrido desde el fotograma anterior.
    public override void _Process(double delta)
    {
        if (this.Muerto)
            return;

        ProcessMovimiento(delta);
        ProcessPowerUps(delta);
    }

    private void ProcessMovimiento(double delta)
    {
        // GetVector combina las cuatro acciones en un vector de longitud máxima 1:
        // con teclado da direcciones completas (y normaliza las diagonales); con stick, valores intermedios.
        Vector2 direccion = Input.GetVector(
            ConstantesAcciones.MOVER_IZQUIERDA,
            ConstantesAcciones.MOVER_DERECHA,
            ConstantesAcciones.MOVER_ARRIBA,
            ConstantesAcciones.MOVER_ABAJO);

        bool enMovimiento = direccion != Vector2.Zero;

        // Indicamos la animación según si está en movimiento o parado.
        if (enMovimiento)
            this.AnimatedSprite2D.Play();
        else
            this.AnimatedSprite2D.Stop();

        Vector2 velocidad = direccion * this.Velocidad.Valor;

        // Utilizar el valor delta asegura que el movimiento se mantenga consistente incluso si la velocidad de cuadros cambia.
        this.Position += velocidad * (float)delta;

        // Evitamos que el jugador se salga de la pantalla.
        this.Position = new Vector2(x: Mathf.Clamp(Position.X, 0, TamanoPantalla.X), y: Mathf.Clamp(Position.Y, 0, TamanoPantalla.Y));

        // Parado conserva la última orientación.
        if (enMovimiento)
            RotarSpriteADireccion(direccion, this.AnimatedSprite2D);
    }

    private static void RotarSpriteADireccion(Vector2 direccion, AnimatedSprite2D animatedSprite2D)
    {
        // El sprite mira hacia arriba con rotación 0; Angle() mide desde la derecha, de ahí los 90º.
        float angulo = direccion.Angle() + Mathf.Pi / 2;

        // Redondeamos a una de las 8 direcciones (cada 45º), como con el teclado:
        // con el stick, el ángulo casi nunca es exacto y el sprite temblaría.
        animatedSprite2D.Rotation = Mathf.Snapped(angulo, Mathf.Pi / 4);
    }

    private void ProcessPowerUps(double delta)
    {
        foreach (var powerUp in PowerUpsActivos.ToList())
        {
            powerUp.ProcessPowerUp(delta, this);
        }
    }

    public void Start(Vector2 position)
    {
        LimpiarPowerUps();

        // Ponemos al jugador en la posición inicial indicada.
        this.Position = position;

        // Mostramos y activamos las colisiones del jugador.
        Show();

        this.Muerto = false;
        this.Vida = this.VidaMaxima;

        this.CollisionShape2D.SetDeferred(CollisionShape2D.PropertyName.Disabled, false);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is Enemigo)
        {
            this.CallDeferred(nameof(OnBodyEnteredEnemigo));
        }
    }

    private async void OnBodyEnteredEnemigo()
    {
        if (this.Invulnerable.Valor) { LoggerJuego.Info("Jugador golpeado por enemigo pero es invulnerable."); }
        else
        {
            LoggerJuego.Info("Jugador golpeado por enemigo.");
            // Provocamos un shacek de la cámara.

            this.Vida -= 1;

            float shake = this.Vida == 0 ? 0.6f : 0.4f;
            Juego.Camara?.AddTrauma(shake);
        }
    }

    public async void Morir()
    {
        if (Muerto)
            return;

        // Marcamos al jugador como muerto.
        this.Muerto = true;

        // Desactivamos la colisión para que la señal no se siga emitiendo.
        // Debe ser diferido ya que no podemos cambiar las propiedades físicas en un callback de física.
        this.CollisionShape2D.SetDeferred(CollisionShape2D.PropertyName.Disabled, true);

        LimpiarPowerUps();

        // Emitimos la señal de que hemos sido golpeados y esperamos dos segundos.
        EmitSignal(SignalName.MuerteJugador);

        Global.GestorAudio.ReproducirSonido("game_over_arcade.mp3");

        // Iniciamos la animación de muerte del jugador.
        await AnimacionMuerte();
    }

    private async Task AnimacionMuerte()
    {
        // Paramamos la animación del sprite y cambiamos el color a rojo.
        this.AnimatedSprite2D.Stop();
        this.AnimatedSprite2D.Modulate = new Color(ConstantesColores.ROJO_PASTEL);

        await UtilidadesNodos.EsperarSegundos(this, 0.5);

        // Escondemos el sprite del jugador.
        AnimatedSprite2D.Hide();
        // Restauramos el color original del sprite.
        this.AnimatedSprite2D.Modulate = new Color(1, 1, 1);

        ExplosionMuerte.Show();
        ExplosionMuerte.Emitting = true;

        await UtilidadesNodos.EsperarSegundos(this, 2.0);

        EmitSignal(SignalName.AnimacionMuerteJugadorTerminada);
    }

    public void SetSpriteAlpha(float alpha)
    {
        var color = AnimatedSprite2D.Modulate;
        color.A = alpha;
        AnimatedSprite2D.Modulate = color;
    }
    public void SetSpriteColor(Color color)
    {
        AnimatedSprite2D.Modulate = color;
    }

    #region PowerUps

    // Añade un PowerUp como hijo del jugador
    internal void AnadirPowerUp(PowerUp powerUp)
    {
        if (powerUp == null) return;
        if (_PowerUpsActivos.Contains(powerUp)) return;

        powerUp.Reparent(this);
        _PowerUpsActivos.Add(powerUp);
    }

    // Comprueba si hay un PowerUp del tipo exacto
    internal bool TienePowerUpDeTipo(Type type)
    {
        if (type == null) return false;
        return PowerUpsActivos.Any(p => p.GetType() == type);
    }

    // Comprueba si hay un PowerUp del tipo T
    public bool TienePowerUpDeTipo<T>() where T : PowerUp
    {
        return PowerUpsActivos.OfType<T>().Any();
    }

    // Comprueba si existe esta instancia concreta de PowerUp
    internal bool TienePowerUp(PowerUp powerUp)
    {
        return powerUp?.GetParent() == this;
    }

    // Obtiene todos los PowerUps del tipo T
    public List<T> ObtenerPowerUps<T>() where T : PowerUp
    {
        return PowerUpsActivos.OfType<T>().ToList();
    }

    // Obtiene el primer PowerUp del tipo T
    public T ObtenerPowerUp<T>() where T : PowerUp
    {
        return PowerUpsActivos.OfType<T>().FirstOrDefault();
    }

    // Obtiene el primer PowerUp del tipo indicado
    public PowerUp ObtenerPowerUp(Type type)
    {
        if (type == null) return null;
        return PowerUpsActivos.FirstOrDefault(p => p.GetType() == type);
    }

    // Quita todos los PowerUps de un tipo específico
    internal void QuitarPowerUps(Type type)
    {
        if (type == null) return;
        foreach (var powerUp in _PowerUpsActivos.ToArray())
        {
            if (powerUp.GetType() == type)
                QuitarPowerUp(powerUp);
        }
    }

    // Quita un PowerUp específico (por instancia)
    internal void QuitarPowerUp(PowerUp powerUp)
    {
        if (powerUp == null) return;
        if (!_PowerUpsActivos.Remove(powerUp)) return;
        if (powerUp.GetParent() != this) return;

        RemoveChild(powerUp);
        powerUp.CallDeferred(Node.MethodName.QueueFree);
    }

    public void QuitarPowerUps<T>() where T : PowerUp
    {
        foreach (var powerUp in ObtenerPowerUps<T>())
            QuitarPowerUp(powerUp);
    }

    private void LimpiarPowerUps()
    {
        foreach (var powerUp in _PowerUpsActivos.ToList())
        {
            QuitarPowerUp(powerUp);
        }

        List<PowerUp> powerUps = UtilidadesNodos.ObtenerNodosDeTipo<PowerUp>(this);
        if (powerUps.Any())
        {
            LoggerJuego.Warn("Existen PowerUps en Jugador no registrados en la lista de PowerUpsActivos.");
            foreach (var powerUp in powerUps.ToList())
            {
                RemoveChild(powerUp);
                powerUp.CallDeferred(Node.MethodName.QueueFree);
            }
        }
    }
    #endregion
}
