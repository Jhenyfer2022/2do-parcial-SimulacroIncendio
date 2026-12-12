using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Controla las fases del simulacro: clases normales -> fuego detectado -> alarma/evacuación -> resultados.
public class GestorEmergencia : MonoBehaviour
{
    public enum Fase { Normal, Fuego, Alarma, Terminado }

    [Header("Tiempos (segundos)")]
    [SerializeField] float segundosHastaFuego = 12f;
    [SerializeField] float segundosAlarmaAutomatica = 60f;   // si nadie pulsa la alarma, salta el detector
    [SerializeField] float segundosHastaBloqueo = 60f;       // tras la alarma, se bloquea una salida

    [Header("Eventos extra")]
    [SerializeField] UnityEvent alIniciarFuego;
    [SerializeField] UnityEvent alIniciarEmergencia;

    [Header("Sistemas")]
    [SerializeField] PropagadorFuego propagador;
    [SerializeField] HumoAmbiente humo;
    [SerializeField] LucesAlarma luces;
    [SerializeField] BloqueoRuta bloqueo;
    [SerializeField] AudioSource sirena;
    [SerializeField] SenalSalida[] senales;

    [Header("Personas")]
    [SerializeField] PersonaEvacuando[] personas;
    [SerializeField] PersonaRescatable[] rescatables;
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] int personasSalvadasParaExito = 3;
    [SerializeField] int puntosPorDesorientada = 10;

    [Header("Resultados")]
    [SerializeField] GameObject pantallaResultados;
    [SerializeField] Text textoResultados;
    [SerializeField] Text tituloResultados;

    Fase fase = Fase.Normal;
    float inicio;
    float inicioAlarma = -1f;
    float tiempoFinal;
    int personasEnPatio;
    bool misionPulsador;
    bool misionPuerta;
    bool extintorRecogido;
    readonly HashSet<PersonaEvacuando> llegadas = new HashSet<PersonaEvacuando>();

    public static GestorEmergencia Instancia { get; private set; }
    public Fase FaseActual => fase;
    public bool FuegoIniciado => fase != Fase.Normal;
    public bool EmergenciaActiva => fase == Fase.Alarma;
    public bool Finalizado => fase == Fase.Terminado;
    public Transform PuntoEncuentro => puntoEncuentro;
    public int MisionesCumplidas => (misionPulsador ? 1 : 0) + (misionPuerta ? 1 : 0);
    public int PersonasSalvables => (rescatables != null ? rescatables.Length : 0) + ContarDesorientadas();

    void Awake()
    {
        Instancia = this;
        Time.timeScale = 1f;
    }

    void Start()
    {
        inicio = Time.time;
        if (pantallaResultados != null) pantallaResultados.SetActive(false);
        SaludJugador jugador = FindAnyObjectByType<SaludJugador>();
        if (humo != null && jugador != null) humo.RegistrarJugador(jugador);
        Invoke(nameof(IniciarFuego), segundosHastaFuego);
    }

    void Update()
    {
        if (fase == Fase.Terminado && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            Reiniciar();
        }
    }

    // Fase 1: aparece el fuego en el laboratorio. La gente sigue en clase hasta que suene la alarma.
    public void IniciarFuego()
    {
        if (fase != Fase.Normal) return;
        fase = Fase.Fuego;
        if (propagador != null) propagador.Iniciar();
        if (humo != null) humo.Activar();
        alIniciarFuego.Invoke();
        HUDSimulacro.Aviso("¡Huele a humo! Hay fuego en el Laboratorio de Redes. Activa la alarma (pulsador rojo).", 6f);
        Invoke(nameof(AlarmaAutomatica), segundosAlarmaAutomatica);
    }

    void AlarmaAutomatica()
    {
        if (fase == Fase.Fuego)
        {
            HUDSimulacro.Aviso("El detector de humo activó la alarma automáticamente.", 4f);
            IniciarEmergencia();
        }
    }

    // Fase 2: suena la alarma, se cortan las luces normales y todos evacúan.
    public void IniciarEmergencia()
    {
        if (fase == Fase.Terminado || fase == Fase.Alarma) return;
        if (fase == Fase.Normal) IniciarFuego();
        fase = Fase.Alarma;
        inicioAlarma = Time.time;
        CancelInvoke(nameof(AlarmaAutomatica));
        Debug.Log("¡Empezó la emergencia!");

        foreach (PersonaEvacuando persona in personas)
        {
            if (persona != null) persona.Evacuar();
        }
        if (luces != null) luces.Activar();
        if (sirena != null) sirena.Play();
        if (senales != null)
        {
            foreach (SenalSalida senal in senales)
            {
                if (senal != null) senal.ActivarEmergencia();
            }
        }
        if (bloqueo != null) bloqueo.Programar(segundosHastaBloqueo);
        alIniciarEmergencia.Invoke();
        HUDSimulacro.Aviso("ALARMA: evacúa hacia el patio. Ayuda a las personas atrapadas (E).", 5f);
    }

    public void CompletarMisionPulsador()
    {
        if (misionPulsador) return;
        misionPulsador = true;
        HUDSimulacro.Aviso("Misión cumplida: activaste la alarma.", 3f);
    }

    public void CompletarMisionPuerta()
    {
        if (misionPuerta) return;
        misionPuerta = true;
        HUDSimulacro.Aviso("Misión cumplida: cerraste la puerta antihumo. El humo avanza más lento.", 4f);
    }

    // Compatibilidad con la versión de clase.
    public void CompletarMision() { CompletarMisionPuerta(); }
    public void PersonaRescatada() { }

    public void ExtintorRecogido() { extintorRecogido = true; }
    public void ExtintorSoltado() { extintorRecogido = false; }

    public void PersonaEnPatio(PersonaEvacuando persona)
    {
        if (llegadas.Add(persona)) personasEnPatio++;
    }

    public void LlegadaAlEncuentro()
    {
        if (fase == Fase.Terminado) return;
        if (fase == Fase.Normal)
        {
            HUDSimulacro.Aviso("Todavía no hay ninguna emergencia.", 2f);
            return;
        }
        int salvadas = ContarSalvadas();
        bool exito = salvadas >= Mathf.Min(personasSalvadasParaExito, PersonasSalvables);
        Terminar(exito, exito
            ? "Llegaste al punto de encuentro y ayudaste a suficientes personas."
            : "Llegaste al punto de encuentro, pero dejaste atrás a personas que necesitaban ayuda (mínimo " + personasSalvadasParaExito + ").");
    }

    public void PerderSimulacro()
    {
        Terminar(false, "El fuego o el humo te alcanzaron antes de llegar al patio.");
    }

    int ContarDesorientadas()
    {
        int n = 0;
        if (personas == null) return 0;
        foreach (PersonaEvacuando p in personas)
        {
            if (p != null && p.EsDesorientada) n++;
        }
        return n;
    }

    // Cuenta a quienes el jugador rescató o guió y llegaron con él al patio.
    int ContarSalvadas()
    {
        int n = 0;
        Vector3 patio = puntoEncuentro != null ? puntoEncuentro.position : Vector3.zero;
        if (rescatables != null)
        {
            foreach (PersonaRescatable r in rescatables)
            {
                if (r != null && r.Rescatada && Vector3.Distance(r.transform.position, patio) < 25f) n++;
            }
        }
        if (personas != null)
        {
            foreach (PersonaEvacuando p in personas)
            {
                if (p != null && p.EsDesorientada && p.FueGuiada &&
                    Vector3.Distance(p.transform.position, patio) < 25f) n++;
            }
        }
        return n;
    }

    // Puntaje: cada persona rescatada vale sus puntos (Decano 100) y cada desorientada guiada 10.
    // Con soloEnPatio = true cuenta solo a quienes ya llegaron al patio (puntaje final).
    public int Puntaje(bool soloEnPatio)
    {
        int total = 0;
        Vector3 patio = puntoEncuentro != null ? puntoEncuentro.position : Vector3.zero;
        if (rescatables != null)
            foreach (PersonaRescatable r in rescatables)
                if (r != null && r.Rescatada && (!soloEnPatio || Vector3.Distance(r.transform.position, patio) < 25f))
                    total += r.Puntos;
        if (personas != null)
            foreach (PersonaEvacuando p in personas)
                if (p != null && p.EsDesorientada && p.FueGuiada && (!soloEnPatio || Vector3.Distance(p.transform.position, patio) < 25f))
                    total += puntosPorDesorientada;
        return total;
    }

    public int PuntajeMaximo()
    {
        int total = ContarDesorientadas() * puntosPorDesorientada;
        if (rescatables != null)
            foreach (PersonaRescatable r in rescatables) if (r != null) total += r.Puntos;
        return total;
    }

    PersonaRescatable Decano()
    {
        if (rescatables == null) return null;
        foreach (PersonaRescatable r in rescatables) if (r != null && r.EsDecano) return r;
        return null;
    }

    bool DecanoSalvado()
    {
        PersonaRescatable d = Decano();
        Vector3 patio = puntoEncuentro != null ? puntoEncuentro.position : Vector3.zero;
        return d != null && d.Rescatada && Vector3.Distance(d.transform.position, patio) < 25f;
    }

    public int ContarSiguiendo()
    {
        int n = 0;
        if (rescatables != null)
            foreach (PersonaRescatable r in rescatables) if (r != null && r.Rescatada) n++;
        if (personas != null)
            foreach (PersonaEvacuando p in personas) if (p != null && p.EsDesorientada && p.FueGuiada) n++;
        return n;
    }

    float TiempoEvacuacion()
    {
        if (fase == Fase.Terminado) return tiempoFinal;
        return Time.time - (inicioAlarma >= 0f ? inicioAlarma : inicio);
    }

    void Terminar(bool exito, string motivo)
    {
        if (fase == Fase.Terminado) return;
        tiempoFinal = Time.time - (inicioAlarma >= 0f ? inicioAlarma : inicio);
        fase = Fase.Terminado;
        CancelInvoke();

        if (pantallaResultados != null) pantallaResultados.SetActive(true);
        if (tituloResultados != null)
        {
            tituloResultados.text = exito ? "SIMULACRO EXITOSO" : "SIMULACRO FALLIDO";
            tituloResultados.color = exito ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.35f, 0.3f);
        }
        if (textoResultados != null)
        {
            textoResultados.text =
                "Tiempo de evacuación: " + FormatoTiempo(tiempoFinal) + "\n" +
                "Personas salvadas: " + ContarSalvadas() + " / " + PersonasSalvables + "\n" +
                "PUNTAJE: " + Puntaje(true) + " / " + PuntajeMaximo() + " pts\n" +
                "   Decano rescatado (100 pts): " + (DecanoSalvado() ? "sí" : "no") + "\n" +
                "Personas evacuadas al patio: " + personasEnPatio + " / " + (personas != null ? personas.Length : 0) + "\n" +
                "Misiones cumplidas: " + MisionesCumplidas + " / 2\n" +
                "   Pulsador de alarma: " + (misionPulsador ? "sí" : "no") + "\n" +
                "   Puerta antihumo cerrada: " + (misionPuerta ? "sí" : "no") + "\n\n" +
                "Resultado: " + (exito ? "ÉXITO" : "FRACASO") + "\n" + motivo;
        }
        if (sirena != null) sirena.Stop();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ControladorPrimeraPersona controlador = FindAnyObjectByType<ControladorPrimeraPersona>();
        if (controlador != null) controlador.enabled = false;
        Time.timeScale = 0f;
    }

    public string ResumenHUD()
    {
        StringBuilder sb = new StringBuilder();
        string faseTexto = fase == Fase.Normal ? "Clases normales" :
                           fase == Fase.Fuego ? "<color=#ffb040>¡FUEGO! Activa la alarma</color>" :
                           fase == Fase.Alarma ? "<color=#ff5040>ALARMA - EVACUAR</color>" : "Terminado";
        sb.Append(faseTexto).Append("   ").Append(FormatoTiempo(TiempoEvacuacion())).Append('\n');
        sb.Append(Marca(misionPulsador)).Append("Activar el pulsador de alarma\n");
        sb.Append(Marca(misionPuerta)).Append("Cerrar la puerta antihumo del laboratorio\n");
        int siguiendo = ContarSiguiendo();
        sb.Append(Marca(siguiendo >= PersonasSalvables)).Append("Ayudar a personas atrapadas/desorientadas: ")
          .Append(siguiendo).Append('/').Append(PersonasSalvables).Append('\n');
        PersonaRescatable decano = Decano();
        if (decano != null)
            sb.Append(Marca(decano.Rescatada)).Append("Rescatar al Decano (Oficina, piso 4): 100 pts\n");
        sb.Append(Marca(false)).Append("Llegar al patio (punto de encuentro)\n");
        sb.Append("<color=#ffd040>Puntaje: ").Append(Puntaje(false)).Append(" / ").Append(PuntajeMaximo())
          .Append(" pts</color> (se asegura en el patio)\n");
        sb.Append("Evacuados en el patio: ").Append(personasEnPatio).Append('/').Append(personas != null ? personas.Length : 0);
        if (extintorRecogido) sb.Append("\nExtintor en mano: clic izquierdo para usar, Q para soltar");
        return sb.ToString();
    }

    static string Marca(bool hecho) => hecho ? "<color=#60ff70>[x]</color> " : "[ ] ";

    static string FormatoTiempo(float s)
    {
        int m = Mathf.FloorToInt(s / 60f);
        return m.ToString("00") + ":" + (s - m * 60f).ToString("00.0");
    }

    public void Reiniciar()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
