#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

// Solo editor: juega el simulacro de forma automática y guarda cada cuadro (30 fps)
// para armar los videos de demostración. Lo crea Herramientas > FICCT > Grabar video.
//   modo "ganar":  pulsador, extintor, puerta antihumo, rescata a 3 personas (incluido el docente) y llega al patio.
//   modo "perder": ignora la alarma, sube por el Decano e intenta apagar un fuego grande: el fuego lo alcanza.
public class PilotoVideo : MonoBehaviour
{
    public string modo = "ganar";
    const int FPS = 30;
    const int ANCHO = 1280, ALTO = 720;
    const float H = 3.5f;

    Transform jugador;
    CharacterController cc;
    ControladorPrimeraPersona controlador;
    Transform camara;
    Camera cam;
    ExtintorJugador extintor;
    GestorEmergencia gestor;
    SaludJugador salud;
    float pitch;

    RenderTexture rt;
    Texture2D lectura;
    string carpeta;
    int cuadro;
    float tiempoAlarma = -1f, tiempoFin = -1f;
    bool terminado;

    void Start()
    {
        Time.captureFramerate = FPS;
        carpeta = Path.GetFullPath("Temp/video_" + modo);
        if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        Directory.CreateDirectory(carpeta);

        GameObject j = GameObject.Find("Jugador");
        jugador = j.transform;
        cc = j.GetComponent<CharacterController>();
        controlador = j.GetComponent<ControladorPrimeraPersona>();
        controlador.enabled = false;               // el piloto mueve al jugador
        cam = j.GetComponentInChildren<Camera>();
        camara = cam.transform;
        extintor = FindAnyObjectByType<ExtintorJugador>();
        gestor = GestorEmergencia.Instancia;
        salud = j.GetComponent<SaludJugador>();

        // La cámara dibuja en una textura de 1280x720; el HUD pasa a "Screen Space - Camera" para salir en el video.
        rt = new RenderTexture(ANCHO, ALTO, 24);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        Canvas hud = GameObject.Find("HUD").GetComponent<Canvas>();
        hud.renderMode = RenderMode.ScreenSpaceCamera;
        hud.worldCamera = cam;
        hud.planeDistance = 0.12f;
        lectura = new Texture2D(ANCHO, ALTO, TextureFormat.RGB24, false);

        Estado("Inicio modo=" + modo);
        StartCoroutine(Grabar());
        StartCoroutine(modo == "perder" ? GuionPerder() : GuionGanar());
    }

    // ------------------------------------------------------------------ grabación
    IEnumerator Grabar()
    {
        var fin = new WaitForEndOfFrame();
        while (true)
        {
            yield return fin;
            RenderTexture previo = RenderTexture.active;
            RenderTexture.active = rt;
            lectura.ReadPixels(new Rect(0, 0, ANCHO, ALTO), 0, 0);
            lectura.Apply(false);
            RenderTexture.active = previo;
            cuadro++;
            File.WriteAllBytes(Path.Combine(carpeta, "f_" + cuadro.ToString("00000") + ".jpg"), lectura.EncodeToJPG(88));

            if (tiempoAlarma < 0f && gestor.EmergenciaActiva) tiempoAlarma = cuadro / (float)FPS;
            if (tiempoFin < 0f && gestor.Finalizado) tiempoFin = cuadro / (float)FPS;
            if (cuadro % FPS == 0)
                Estado("cuadro=" + cuadro + " t=" + Time.time.ToString("F1") + " vida=" + salud.Vida.ToString("F0") +
                       " fase=" + gestor.FaseActual + " pos=" + jugador.position.ToString("F1"));
            // Termina 8 s después de la pantalla de resultados (o a los 4 minutos por seguridad).
            if ((tiempoFin > 0f && cuadro / (float)FPS > tiempoFin + 8f) || cuadro > FPS * 240)
            {
                Terminar();
                yield break;
            }
        }
    }

    void Terminar()
    {
        if (terminado) return;
        terminado = true;
        File.WriteAllText(Path.Combine(carpeta, "meta.txt"),
            "cuadros=" + cuadro + "\nalarma=" + tiempoAlarma.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            "\nfin=" + tiempoFin.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n");
        foreach (UnityEngine.UI.Text t in FindObjectsByType<UnityEngine.UI.Text>())
            if (t.transform.parent != null && t.transform.parent.name == "PanelResultados") Estado("RESULTADO: " + t.text);
        Estado("FIN DEL VIDEO");
        Time.captureFramerate = 0;
        UnityEditor.EditorApplication.isPlaying = false;
    }

    void Estado(string s)
    {
        File.AppendAllText(Path.GetFullPath("Temp/video_" + modo + "_estado.txt"), s + "\n");
    }

    // ------------------------------------------------------------------ guiones
    IEnumerator GuionGanar()
    {
        // Clase normal en el Aula 320.
        yield return Mirar(new Vector3(5.5f, 2 * H + 1.3f, 14.5f), 2.5f);
        yield return Mirar(new Vector3(1.5f, 2 * H + 1.0f, 12f), 2.5f);
        yield return Mirar(new Vector3(10f, 2 * H + 1.0f, 12f), 2.5f);
        while (!gestor.FuegoIniciado) yield return Mirar(new Vector3(5.5f, 2 * H + 1.5f, 9f), 0.5f);
        yield return Esperar(1.5f);

        // 1. Pulsador de alarma.
        yield return Ir(new Vector3(5.5f, 2 * H, 8f));
        yield return Ir(new Vector3(3.1f, 2 * H, 7.6f));
        yield return Mirar(new Vector3(3f, 2 * H + 1.4f, 8.8f), 1.2f);
        FindAnyObjectByType<PulsadorAlarma>().Activar();
        yield return Mirar(new Vector3(12f, 2 * H + 2.6f, 7.5f), 2f);     // luces de emergencia

        // 2. Extintor.
        yield return Ir(new Vector3(8f, 2 * H, 7.5f));
        yield return Mirar(extintor.transform.position, 1f);
        extintor.Recoger(jugador.gameObject);
        yield return Esperar(1f);

        // 3. Puerta antihumo del Laboratorio de Redes.
        yield return Ir(new Vector3(26.4f, 2 * H, 7.1f), 4.5f);
        yield return Mirar(new Vector3(27.5f, 2 * H + 0.8f, 3f), 2f);       // el fuego de origen
        PuertaHumo puerta = FindAnyObjectByType<PuertaHumo>();
        yield return Mirar(new Vector3(26.2f, 2 * H + 1.3f, 6.15f), 1f);
        puerta.Cerrar();
        yield return Mirar(new Vector3(27.5f, 2 * H + 1.2f, 6f), 1.5f);

        // 4. Fuego pequeño del pasillo: se apaga con el extintor.
        yield return Ir(new Vector3(23f, 2 * H, 7.5f));
        yield return Apagar(BuscarFuego("Fuego_Pasillo_P3"));

        // 5. Estudiante atrapada en el Aula 311.
        yield return Rescatar("Atrapada_Aula311", new Vector3(14.5f, 2 * H, 2.7f));
        yield return MirarSeguidores(1.5f);

        // 6. Bajar al piso 2: docente herida del Laboratorio de Computación.
        yield return Ir(new Vector3(27.5f, 1 * H, 7.4f));
        yield return MirarSeguidores(1.2f);
        yield return Rescatar("Herida_LabComputacion", new Vector3(27.5f, 1 * H, 6.4f));

        // 7. Persona desorientada del piso 2 (si está cerca de la ruta).
        PersonaEvacuando desorientada = BuscarDesorientada(1);
        if (desorientada != null)
        {
            yield return Ir(desorientada.transform.position, 4f, 1.7f, 20f);
            yield return Mirar(desorientada.transform.position + Vector3.up * 1.5f, 1f);
            if (desorientada.PuedeGuiarse) desorientada.Guiar(jugador);
            yield return Esperar(0.8f);
        }

        // 8. El docente del Aula 221.
        yield return Rescatar("Docente_Moreno_Aula221", new Vector3(16.5f, 1 * H, 11.3f));
        yield return EsperarSeguidores(4.5f, 6f);

        // 9. Bajar y salir por la salida de emergencia hasta el patio.
        yield return Ir(new Vector3(31.5f, 0f, 7.5f));
        yield return Ir(new Vector3(37f, 0f, 7.5f));
        yield return MirarSeguidores(1.5f);
        yield return Ir(new Vector3(-6.5f, 0f, 2.5f), 4f, 0.6f, 60f);
        yield return EsperarSeguidores(7f, 25f);
        yield return Ir(new Vector3(-14f, 0f, 7.5f));
        while (!gestor.Finalizado) yield return null;
    }

    IEnumerator GuionPerder()
    {
        yield return Mirar(new Vector3(5.5f, 2 * H + 1.3f, 14.5f), 2.5f);
        yield return Mirar(new Vector3(10f, 2 * H + 1.0f, 12f), 2.5f);
        while (!gestor.FuegoIniciado) yield return Mirar(new Vector3(5.5f, 2 * H + 1.5f, 9f), 0.5f);
        yield return Esperar(1f);

        // No activa la alarma: va directo por el extintor y sube al piso 4.
        yield return Ir(new Vector3(5.5f, 2 * H, 8f));
        yield return Ir(new Vector3(8f, 2 * H, 7.5f));
        yield return Mirar(extintor.transform.position, 0.8f);
        extintor.Recoger(jugador.gameObject);

        yield return Rescatar("Atrapada_Aula420", new Vector3(5.5f, 3 * H, 12.2f));
        yield return Rescatar("Secretaria_Decanato", new Vector3(15.6f, 3 * H, 10.0f));
        yield return Rescatar("Decano_Oficina", new Vector3(18.3f, 3 * H, 11.6f));
        yield return Mirar(new Vector3(16.5f, 3 * H + 1.8f, 14.8f), 1.5f);

        // Busca una salida por el pasillo lleno de humo.
        yield return Ir(new Vector3(3f, 3 * H, 7.5f));
        yield return Mirar(new Vector3(0f, 3 * H + 1.5f, 7.5f), 1.5f);

        // Intenta apagar el fuego grande del Aula 412 y el fuego lo alcanza.
        Fuego grande = BuscarFuego("Fuego_Aula412");
        yield return Ir(new Vector3(27.5f, 3 * H, 7.3f));
        Vector3 centro = grande.transform.position + Vector3.up * 0.5f;
        while (!grande.Encendido) yield return Mirar(centro, 0.5f);
        yield return Mirar(centro, 1f);
        extintor.UsoAutomatico = true;
        yield return Mirar(centro, 3f);
        yield return Recto(new Vector3(27.5f, 3 * H, 4.3f), 1.2f, centro);
        float limite = Time.time + 20f;
        while (!gestor.Finalizado && Time.time < limite) yield return Mirar(centro, 0.5f);
        extintor.UsoAutomatico = false;
        while (!gestor.Finalizado) yield return null;
    }

    // ------------------------------------------------------------------ acciones
    IEnumerator Rescatar(string nombre, Vector3 desde)
    {
        PersonaRescatable p = GameObject.Find(nombre).GetComponent<PersonaRescatable>();
        yield return Ir(desde);
        yield return Mirar(p.transform.position + Vector3.up * 0.7f, 1.2f);
        p.Interactuar(jugador);
        yield return Esperar(1f);
    }

    IEnumerator Apagar(Fuego f)
    {
        if (f == null) yield break;
        Vector3 centro = f.transform.position + Vector3.up * 0.4f;
        float limite = Time.time + 20f;
        while (!f.Encendido && Time.time < limite) yield return Mirar(centro, 0.3f);
        yield return Mirar(centro, 0.8f);
        extintor.UsoAutomatico = true;
        limite = Time.time + 8f;
        while (f.Encendido && Time.time < limite) yield return Mirar(centro, 0.2f);
        extintor.UsoAutomatico = false;
        yield return Esperar(1f);
    }

    // Camina por el NavMesh hasta el destino (recalcula la ruta cada 0.4 s).
    IEnumerator Ir(Vector3 destino, float vel = 4f, float tolerancia = 0.4f, float limite = 45f)
    {
        float inicio = Time.time, recalculo = 0f, revision = Time.time + 1.5f;
        Vector3[] esquinas = { jugador.position, destino };
        int i = 1;
        Vector3 ultimaPos = jugador.position;
        NavMeshPath ruta = new NavMeshPath();
        // Si el destino cae sobre un mueble, se usa el punto caminable más cercano.
        if (NavMesh.SamplePosition(destino, out NavMeshHit valido, 2f, NavMesh.AllAreas)) destino = valido.position;
        while (true)
        {
            Vector3 pos = jugador.position;
            if (Plano(pos, destino) < tolerancia && Mathf.Abs(pos.y - destino.y) < 1.3f) yield break;
            if (Time.time - inicio > limite || gestor.Finalizado) { Estado("Ir: límite hacia " + destino); yield break; }
            if (Time.time >= recalculo)
            {
                recalculo = Time.time + 0.4f;
                if (NavMesh.SamplePosition(pos, out NavMeshHit a, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(destino, out NavMeshHit b, 2f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, ruta) && ruta.corners.Length > 1)
                {
                    esquinas = ruta.corners;
                    i = 1;
                }
            }
            while (i < esquinas.Length - 1 && Plano(pos, esquinas[i]) < 0.35f) i++;
            Vector3 dir = esquinas[i] - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) dir = destino - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                dir.Normalize();
                jugador.rotation = Quaternion.RotateTowards(jugador.rotation, Quaternion.LookRotation(dir), 200f * Time.deltaTime);
                pitch = Mathf.MoveTowards(pitch, 6f, 60f * Time.deltaTime);
                camara.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                // Frena en las curvas cerradas para que el giro de la cámara se vea natural.
                float alineado = Mathf.Clamp01(Vector3.Dot(jugador.forward, dir));
                Vector3 mov = dir * vel * Mathf.Lerp(0.35f, 1f, alineado) * Time.deltaTime;
                mov.y = -6f * Time.deltaTime;
                cc.Move(mov);
            }
            // Si se traba (gente o muebles), salta a la siguiente esquina de la ruta.
            if (Time.time > revision)
            {
                if (Plano(jugador.position, ultimaPos) < 0.25f)
                {
                    // Ya está prácticamente en el destino: se da por llegado.
                    if (Plano(jugador.position, destino) < 1.2f && Mathf.Abs(jugador.position.y - destino.y) < 1.3f) yield break;
                    Estado("Ir: destrabando en " + jugador.position);
                    controlador.Teletransportar(esquinas[Mathf.Min(i, esquinas.Length - 1)] + Vector3.up * 0.05f);
                }
                ultimaPos = jugador.position;
                revision = Time.time + 1.5f;
            }
            yield return null;
        }
    }

    // Avanza en línea recta (sin NavMesh) mirando a un punto.
    IEnumerator Recto(Vector3 destino, float vel, Vector3 mirar)
    {
        float limite = Time.time + 8f;
        while (Plano(jugador.position, destino) > 0.15f && Time.time < limite && !gestor.Finalizado)
        {
            Vector3 dir = destino - jugador.position;
            dir.y = 0f;
            Vector3 mov = dir.normalized * vel * Time.deltaTime;
            mov.y = -6f * Time.deltaTime;
            cc.Move(mov);
            Apuntar(mirar);
            yield return null;
        }
    }

    IEnumerator Mirar(Vector3 punto, float segundos)
    {
        float fin = Time.time + segundos;
        while (Time.time < fin && !gestor.Finalizado)
        {
            Apuntar(punto);
            yield return null;
        }
        if (gestor.Finalizado) yield return null;
    }

    void Apuntar(Vector3 punto)
    {
        Vector3 d = punto - camara.position;
        Vector3 plano = new Vector3(d.x, 0f, d.z);
        if (plano.sqrMagnitude > 0.0001f)
            jugador.rotation = Quaternion.RotateTowards(jugador.rotation, Quaternion.LookRotation(plano), 150f * Time.deltaTime);
        float objetivo = -Mathf.Atan2(d.y, plano.magnitude) * Mathf.Rad2Deg;
        pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(objetivo, -60f, 70f), 90f * Time.deltaTime);
        camara.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    IEnumerator Esperar(float s)
    {
        float fin = Time.time + s;
        while (Time.time < fin && !gestor.Finalizado) yield return null;
    }

    List<Transform> Seguidores()
    {
        List<Transform> l = new List<Transform>();
        foreach (PersonaRescatable r in FindObjectsByType<PersonaRescatable>()) if (r.Rescatada) l.Add(r.transform);
        foreach (PersonaEvacuando p in FindObjectsByType<PersonaEvacuando>()) if (p.EsDesorientada && p.FueGuiada) l.Add(p.transform);
        return l;
    }

    IEnumerator MirarSeguidores(float segundos)
    {
        Transform lejano = null;
        float max = -1f;
        foreach (Transform s in Seguidores())
        {
            float d = Vector3.Distance(s.position, jugador.position);
            if (d > max) { max = d; lejano = s; }
        }
        if (lejano != null) yield return Mirar(lejano.position + Vector3.up * 1.3f, segundos);
    }

    IEnumerator EsperarSeguidores(float radio, float maximo)
    {
        float fin = Time.time + maximo;
        while (Time.time < fin && !gestor.Finalizado)
        {
            Transform lejano = null;
            float max = 0f;
            foreach (Transform s in Seguidores())
            {
                float d = Plano(s.position, jugador.position) + Mathf.Abs(s.position.y - jugador.position.y) * 3f;
                if (d > max) { max = d; lejano = s; }
            }
            if (lejano == null || max < radio) break;
            Apuntar(lejano.position + Vector3.up * 1.3f);
            yield return null;
        }
    }

    Fuego BuscarFuego(string nombre)
    {
        foreach (Fuego f in FindObjectsByType<Fuego>(FindObjectsInactive.Include))
            if (f.name == nombre) return f;
        return null;
    }

    PersonaEvacuando BuscarDesorientada(int piso)
    {
        foreach (PersonaEvacuando p in FindObjectsByType<PersonaEvacuando>())
            if (p.EsDesorientada && p.PuedeGuiarse && Mathf.Abs(p.transform.position.y - piso * H) < 1.2f) return p;
        return null;
    }

    static float Plano(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDestroy()
    {
        Time.captureFramerate = 0;
        if (cam != null) cam.targetTexture = null;
        if (rt != null) rt.Release();
    }
}
#endif
