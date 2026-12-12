using UnityEngine;
using UnityEngine.AI;

// Persona atrapada o herida. Espera agachada hasta que el jugador interactúa (E);
// entonces se levanta y lo sigue con NavMesh hasta la salida y el patio.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaRescatable : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;
    [SerializeField] Transform modelo;
    [SerializeField] GameObject indicador;     // "¡AYUDA!" sobre la cabeza
    [SerializeField] string descripcion = "persona herida";
    [SerializeField] float distanciaSeguimiento = 1.8f;

    [Header("Puntaje")]
    [SerializeField] string rol = "Estudiante";
    [SerializeField] int puntos = 20;          // se suman al llegar con el jugador al patio
    [SerializeField] bool esDecano;

    bool rescatada;
    Transform jugador;
    NavMeshAgent agente;
    Vector3 escalaModelo;

    public bool Rescatada => rescatada;
    public int Puntos => puntos;
    public bool EsDecano => esDecano;
    public string Rol => rol;
    public string TextoInteraccion => rescatada
        ? rol + " te está siguiendo (" + puntos + " pts al llegar al patio)"
        : "Ayudar a " + descripcion + " (+" + puntos + " pts) (E)";

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        agente.stoppingDistance = distanciaSeguimiento;
        if (modelo != null)
        {
            escalaModelo = modelo.localScale;
            // Agachada / herida en el suelo.
            modelo.localScale = new Vector3(escalaModelo.x, escalaModelo.y * 0.55f, escalaModelo.z);
        }
    }

    void Start()
    {
        PersonaEvacuando.ActivarAgente(agente);
        if (agente.isOnNavMesh) agente.isStopped = true;
    }

    void Update()
    {
        if (indicador != null && gestor != null) indicador.SetActive(!rescatada && gestor.FuegoIniciado);
        if (!rescatada || jugador == null || !agente.isOnNavMesh) return;
        if (Time.frameCount % 8 == 0)
        {
            float distancia = Vector3.Distance(transform.position, jugador.position);
            agente.speed = distancia > 6f ? 5f : 3.4f;
            agente.SetDestination(jugador.position);
        }
    }

    public void Interactuar(Transform jugadorTransform)
    {
        if (rescatada) return;
        rescatada = true;
        jugador = jugadorTransform;
        if (modelo != null) modelo.localScale = escalaModelo;
        if (agente.isOnNavMesh) agente.isStopped = false;
        if (gestor != null) gestor.PersonaRescatada();
        HUDSimulacro.Aviso(esDecano
            ? "¡Rescataste al Decano! Llévalo al patio para ganar " + puntos + " puntos."
            : "Rescataste a " + descripcion + ". Llévala al patio: +" + puntos + " pts.", 3.5f);
    }
}
