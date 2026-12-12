using UnityEngine;
using UnityEngine.UI;

// La vida del jugador. Si toca el fuego se prende: pierde vida poco a poco,
// la pantalla se pone roja y ve llamas. En el humo pierde vida más rápido de pie que agachado.
// Si la vida llega a 0, pierde el simulacro.
public class SaludJugador : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 100f;
    [SerializeField] float danoPorSegundo = 20f;
    [SerializeField] float segundosEnLlamas = 2f;   // sigue ardiendo un rato después de salir del fuego

    [Header("Humo (daño por segundo con el humo al máximo)")]
    [SerializeField] float danoHumoDePie = 3f;
    [SerializeField] float danoHumoAgachado = 0.8f;

    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Slider barraVida;
    [SerializeField] Image pantallaRoja;
    [SerializeField] ParticleSystem llamasEnVista;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] GameObject mensajeFinal;
    [SerializeField] GestorEmergencia gestor;

    float vida;
    float tiempoEnLlamas;   // segundos que le quedan ardiendo
    bool derrotado;
    float intensidadHumo;

    public float Vida => vida;

    void Start()
    {
        vida = vidaMaxima;
        if (barraVida != null)
        {
            barraVida.maxValue = vidaMaxima;
            barraVida.value = vida;
        }
        if (mensajeFinal != null) mensajeFinal.SetActive(false);
    }

    // La llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender()
    {
        tiempoEnLlamas = segundosEnLlamas;
    }

    public void Humo(float intensidad)
    {
        intensidadHumo = Mathf.Clamp01(intensidad);
    }

    void Update()
    {
        if (derrotado || (gestor != null && gestor.Finalizado)) return;

        bool ardiendo = tiempoEnLlamas > 0f;
        bool agachado = controlador != null && controlador.EstaAgachado;
        float dano = intensidadHumo * (agachado ? danoHumoAgachado : danoHumoDePie);
        if (ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            dano += danoPorSegundo;
        }

        // Time.deltaTime son los segundos desde el cuadro anterior:
        // multiplicar por él hace que se pierda "dano" en cada segundo.
        vida -= dano * Time.deltaTime;
        if (barraVida != null) barraVida.value = vida;
        if (vida <= 0f)
        {
            Perder();
            return;
        }

        MostrarQuemadura(ardiendo);
    }

    void MostrarQuemadura(bool ardiendo)
    {
        // Cuanta menos vida, más roja la pantalla. Mientras arde, además titila.
        float alfa = (1f - vida / vidaMaxima) * 0.5f;
        if (ardiendo) alfa += 0.15f + Mathf.PingPong(Time.time * 2f, 0.15f);
        if (pantallaRoja != null)
        {
            Color color = pantallaRoja.color;
            color.a = alfa;
            pantallaRoja.color = color;
        }

        if (llamasEnVista == null) return;
        // Enciende o apaga las llamas y el sonido solo cuando cambia el estado.
        if (ardiendo && !llamasEnVista.isPlaying)
        {
            llamasEnVista.Play();
            if (sonidoQuemadura != null) sonidoQuemadura.Play();
        }
        else if (!ardiendo && llamasEnVista.isPlaying)
        {
            llamasEnVista.Stop();
            if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        }
    }

    void Perder()
    {
        derrotado = true;
        vida = 0f;
        if (barraVida != null) barraVida.value = 0f;
        if (controlador != null) controlador.enabled = false;   // ya no se mueve, y su OnDisable libera el ratón
        if (llamasEnVista != null) llamasEnVista.Stop();
        if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        if (mensajeFinal != null) mensajeFinal.SetActive(true);
        if (gestor != null) gestor.PerderSimulacro();
        Debug.Log("El jugador no logró evacuar.");
    }
}
