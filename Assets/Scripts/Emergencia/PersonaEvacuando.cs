using UnityEngine;
using UnityEngine.AI;

// Persona con NavMesh. Antes de la alarma camina por su piso (pasillo y aulas).
// Con la alarma evacúa por su salida preferida hasta el patio.
// Si es "desorientada", se queda quieta hasta que el jugador la guía (tecla E).
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaEvacuando : MonoBehaviour
{
    enum Estado { Actividad, Reaccionando, Evacuando, Desorientada, Siguiendo, EnPatio }

    [SerializeField] Transform puntoEncuentro;
    [SerializeField] Transform cuerpo;
    [SerializeField] float alturaRebote = 0.08f;
    [SerializeField] float pasosPorSegundo = 3f;

    [Header("Actividad antes de la alarma")]
    [SerializeField] Transform[] puntosActividad;
    [SerializeField] float velocidadMin = 1.0f;
    [SerializeField] float velocidadMax = 1.6f;

    [Header("Evacuación")]
    [SerializeField] Transform[] rutaEvacuacion;      // salida preferida (principal o de emergencia)
    [SerializeField] float velocidadEvacuacion = 3f;  // cada persona tiene la suya
    [SerializeField] float retrasoReaccion = 1f;
    [SerializeField] float radioPatio = 4f;

    [Header("Desorientada")]
    [SerializeField] bool desorientada;
    [SerializeField] GameObject indicador;            // "?" sobre la cabeza

    NavMeshAgent agente;
    Vector3 posicionCuerpo;
    Estado estado = Estado.Actividad;
    int indiceRuta;
    float siguienteDecision;
    Transform jugador;
    Vector3 destinoPatio;
    bool guiada;

    public bool EsDesorientada => desorientada;
    public bool FueGuiada => guiada;
    public bool PuedeGuiarse => desorientada && estado == Estado.Desorientada;
    public string TextoInteraccion => "Guiar a la persona desorientada (E)";

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        if (cuerpo != null) posicionCuerpo = cuerpo.localPosition;
        agente.speed = Random.Range(velocidadMin, velocidadMax);
        siguienteDecision = Time.time + Random.Range(0.5f, 3f);
        if (indicador != null) indicador.SetActive(false);
    }

    void Start()
    {
        ActivarAgente(agente);
        Vector2 aleatorio = Random.insideUnitCircle * radioPatio;
        if (puntoEncuentro != null) destinoPatio = puntoEncuentro.position + new Vector3(aleatorio.x, 0f, aleatorio.y);
    }

    public void Evacuar()
    {
        if (estado != Estado.Actividad) return;
        estado = Estado.Reaccionando;
        // Cada persona tarda distinto en reaccionar.
        Invoke(nameof(EmpezarEvacuacion), retrasoReaccion);
    }

    void EmpezarEvacuacion()
    {
        if (!agente.isOnNavMesh) return;
        if (desorientada)
        {
            estado = Estado.Desorientada;
            agente.isStopped = true;
            agente.ResetPath();
            if (indicador != null) indicador.SetActive(true);
            return;
        }
        estado = Estado.Evacuando;
        agente.speed = velocidadEvacuacion;
        agente.isStopped = false;
        indiceRuta = 0;
        IrAlSiguientePunto();
    }

    void IrAlSiguientePunto()
    {
        if (!agente.isOnNavMesh) return;
        if (rutaEvacuacion != null && indiceRuta < rutaEvacuacion.Length && rutaEvacuacion[indiceRuta] != null)
        {
            agente.SetDestination(rutaEvacuacion[indiceRuta].position);
        }
        else
        {
            agente.SetDestination(destinoPatio);
        }
    }

    // El jugador la guía: lo sigue hasta llegar al patio.
    public void Guiar(Transform destino)
    {
        if (!PuedeGuiarse) return;
        guiada = true;
        jugador = destino;
        estado = Estado.Siguiendo;
        agente.isStopped = false;
        agente.speed = 3.6f;
        agente.stoppingDistance = 1.6f;
        if (indicador != null) indicador.SetActive(false);
        HUDSimulacro.Aviso("La persona desorientada te sigue. Llévala al patio.", 3f);
    }

    // Lo llama BloqueoRuta: si su salida quedó bloqueada, usa la alternativa y recalcula la ruta.
    public void ReemplazarSalida(Transform bloqueada, Transform alternativa)
    {
        if (rutaEvacuacion != null)
        {
            for (int i = 0; i < rutaEvacuacion.Length; i++)
            {
                if (rutaEvacuacion[i] == bloqueada) rutaEvacuacion[i] = alternativa;
            }
        }
        RecalcularRuta();
    }

    public void RecalcularRuta()
    {
        if (estado == Estado.Evacuando) IrAlSiguientePunto();
    }

    void Update()
    {
        if (!agente.isOnNavMesh) return;
        switch (estado)
        {
            case Estado.Actividad: Actividad(); break;
            case Estado.Evacuando: Evacuando(); break;
            case Estado.Siguiendo: Siguiendo(); break;
        }
        Animar();
    }

    void Actividad()
    {
        if (puntosActividad == null || puntosActividad.Length == 0) return;
        bool llego = !agente.pathPending && agente.remainingDistance < 0.6f;
        if (Time.time >= siguienteDecision && (llego || Time.time >= siguienteDecision + 12f))
        {
            Transform destino = puntosActividad[Random.Range(0, puntosActividad.Length)];
            agente.SetDestination(destino.position + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)));
            // Se queda un rato en cada sitio (conversando, en clase...) antes de moverse.
            siguienteDecision = Time.time + Random.Range(3f, 9f);
        }
    }

    void Evacuando()
    {
        if (agente.pathPending) return;
        bool hayRuta = rutaEvacuacion != null && indiceRuta < rutaEvacuacion.Length;
        if (hayRuta && agente.remainingDistance < 1.5f)
        {
            indiceRuta++;
            IrAlSiguientePunto();
        }
        else if (!hayRuta && Vector3.Distance(transform.position, destinoPatio) < 2f)
        {
            LlegarAlPatio();
        }
    }

    void Siguiendo()
    {
        if (jugador == null) return;
        if (puntoEncuentro != null && Vector3.Distance(transform.position, puntoEncuentro.position) < 8f)
        {
            estado = Estado.Evacuando;
            indiceRuta = int.MaxValue;
            IrAlSiguientePunto();
            return;
        }
        if (Time.frameCount % 10 == 0) agente.SetDestination(jugador.position);
    }

    void LlegarAlPatio()
    {
        estado = Estado.EnPatio;
        agente.ResetPath();
        if (GestorEmergencia.Instancia != null) GestorEmergencia.Instancia.PersonaEnPatio(this);
    }

    void Animar()
    {
        if (cuerpo == null) return;
        float rapidez = agente.velocity.magnitude / Mathf.Max(0.1f, agente.speed);
        float rebote = Mathf.Abs(Mathf.Sin(Time.time * pasosPorSegundo * Mathf.PI)) * alturaRebote * rapidez;
        cuerpo.localPosition = posicionCuerpo + Vector3.up * rebote;
        if (estado == Estado.Desorientada)
        {
            // Mira a un lado y a otro, sin saber hacia dónde ir.
            transform.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.5f) * 70f, 0f);
        }
    }

    // El agente se guarda desactivado en la escena y se activa aquí, cuando el NavMeshSurface
    // ya cargó su NavMesh (en el build, si se activa antes, falla con "no valid NavMesh").
    public static void ActivarAgente(NavMeshAgent agente)
    {
        if (agente.enabled && agente.isOnNavMesh) return;
        if (NavMesh.SamplePosition(agente.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            agente.transform.position = hit.position;
        }
        agente.enabled = true;
    }

    // Compatibilidad con UnityEvents de la versión de clase.
    public void IrAlEncuentro() { Evacuar(); }
}
