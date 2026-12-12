using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Un foco de fuego. Está apagado hasta que el propagador lo enciende.
// Encendido crece con el tiempo (corrutina); si un fuego pequeño crece demasiado se vuelve grande
// y ya no se puede apagar. Quema al jugador que entra en su zona.
public class Fuego : MonoBehaviour
{
    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
    [SerializeField] NavMeshObstacle obstaculo;

    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;

    [Header("Tamaño")]
    [SerializeField] bool esGrande;
    [SerializeField] float vidaPequeno = 20f;
    [SerializeField] float escalaMaxima = 2f;          // cuánto crece respecto a su tamaño inicial
    [SerializeField] float segundosParaCrecer = 90f;
    [SerializeField] bool seVuelveGrande = true;
    [SerializeField] float factorParaVolverseGrande = 1.6f;

    bool encendido;
    Vector3 escalaInicial;
    float vidaInicial;
    SaludJugador jugadorDentro;

    public bool Encendido => encendido;
    public bool EsGrande => esGrande;

    void Awake()
    {
        escalaInicial = transform.localScale;
        vidaInicial = vidaPequeno;
        if (luz != null) luz.enabled = false;
        if (obstaculo == null) obstaculo = GetComponent<NavMeshObstacle>();
        if (obstaculo != null) obstaculo.enabled = false;
        // Las partículas crecen junto con el objeto.
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
    }

    public void Encender()
    {
        if (encendido) return;
        encendido = true;
        if (llamas != null) llamas.Play();
        if (humo != null) humo.Play();
        if (luz != null) luz.enabled = true;
        if (sonido != null) sonido.Play();
        if (obstaculo != null)
        {
            obstaculo.carving = true;
            obstaculo.enabled = true;
        }
        StartCoroutine(Crecer());
    }

    IEnumerator Crecer()
    {
        float t = 0f;
        while (encendido && t < segundosParaCrecer)
        {
            t += Time.deltaTime;
            float factor = Mathf.Lerp(1f, escalaMaxima, t / segundosParaCrecer);
            // El agua del extintor también lo hace encoger.
            float vida = esGrande ? 1f : Mathf.Clamp(vidaPequeno / vidaInicial, 0.35f, 1f);
            transform.localScale = escalaInicial * factor * vida;

            if (!esGrande && seVuelveGrande && factor >= factorParaVolverseGrande)
            {
                esGrande = true;
                HUDSimulacro.Aviso("Un fuego creció demasiado: ya no se puede apagar.", 3f);
            }
            yield return null;
        }
    }

    public bool AplicarAgua(float cantidad)
    {
        if (!encendido || esGrande) return false;
        vidaPequeno -= cantidad;
        if (vidaPequeno <= 0f)
        {
            Apagar();
            return true;
        }
        return false;
    }

    public void Apagar()
    {
        encendido = false;
        StopAllCoroutines();
        if (llamas != null) llamas.Stop();
        if (humo != null) humo.Stop();
        if (luz != null) luz.enabled = false;
        if (sonido != null) sonido.Stop();
        if (obstaculo != null) obstaculo.enabled = false;
        jugadorDentro = null;
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
    }

    void Update()
    {
        if (!encendido) return;

        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, 0f);
        if (luz != null) luz.intensity = intensidadLuz * (0.6f + 0.4f * ruido);

        if (jugadorDentro != null) jugadorDentro.Prender();
    }

    void OnTriggerEnter(Collider otro)
    {
        SaludJugador salud = otro.GetComponentInParent<SaludJugador>();
        if (salud != null && encendido) jugadorDentro = salud;
    }

    void OnTriggerStay(Collider otro)
    {
        if (jugadorDentro == null && encendido)
        {
            SaludJugador salud = otro.GetComponentInParent<SaludJugador>();
            if (salud != null) jugadorDentro = salud;
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponentInParent<SaludJugador>() != null) jugadorDentro = null;
    }
}
