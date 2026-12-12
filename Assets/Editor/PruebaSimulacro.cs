#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Prueba automática del simulacro (solo editor): Herramientas > FICCT > Prueba automática.
// Entra en Play, acciona misiones y escribe un reporte en Temp/prueba_ficct.txt.
[InitializeOnLoad]
public static class PruebaSimulacro
{
    const string CLAVE = "FICCT_PruebaActiva";
    static readonly string RUTA = Path.GetFullPath("Temp/prueba_ficct.txt");
    static double siguiente;
    static int paso;

    static PruebaSimulacro()
    {
        EditorApplication.playModeStateChanged += Cambio;
    }

    [MenuItem("Herramientas/FICCT/Prueba automática")]
    public static void Iniciar()
    {
        File.WriteAllText(RUTA, "Prueba iniciada\n");
        EditorPrefs.SetBool(CLAVE, true);
        EditorApplication.isPlaying = true;
    }

    static void Cambio(PlayModeStateChange e)
    {
        if (!EditorPrefs.GetBool(CLAVE, false)) return;
        if (e == PlayModeStateChange.EnteredPlayMode)
        {
            paso = 0;
            siguiente = 0;
            Application.runInBackground = true;
            Application.logMessageReceived += Log;
            EditorApplication.update += Actualizar;
        }
        else if (e == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Actualizar;
            Application.logMessageReceived -= Log;
            EditorPrefs.SetBool(CLAVE, false);
            Escribir("FIN DE LA PRUEBA");
        }
    }

    static void Log(string msg, string stack, LogType tipo)
    {
        if (tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Warning)
            Escribir("[" + tipo + "] " + msg + "\n" + stack);
        else
            Escribir("[log] " + msg);
    }

    static void Escribir(string s)
    {
        File.AppendAllText(RUTA, s + "\n");
    }

    static void Actualizar()
    {
        if (!EditorApplication.isPlaying) return;
        float t = Time.time;
        GestorEmergencia g = GestorEmergencia.Instancia;
        if (g == null) return;
        if (!g.Finalizado) Time.timeScale = 3f;   // la prueba corre 3x más rápido

        // Acciones del "jugador" de prueba
        if (paso == 0 && t > 10f) { paso++; Object.FindAnyObjectByType<PulsadorAlarma>().Activar(); Escribir("> Pulsador activado"); }
        if (paso == 1 && t > 14f) { paso++; Object.FindAnyObjectByType<PuertaHumo>().Cerrar(); Escribir("> Puerta cerrada"); }
        if (paso == 2 && t > 16f)
        {
            paso++;
            PersonaRescatable r = Object.FindAnyObjectByType<PersonaRescatable>();
            Transform j = GameObject.Find("Jugador").transform;
            j.GetComponent<ControladorPrimeraPersona>().Teletransportar(r.transform.position + Vector3.right * 1.5f);
            r.Interactuar(j);
            Escribir("> Rescate de " + r.name);
        }
        if (paso == 3 && t > 75f)
        {
            paso++;
            Transform j = GameObject.Find("Jugador").transform;
            j.GetComponent<ControladorPrimeraPersona>().Teletransportar(new Vector3(-12f, 0.1f, 7.5f));
            Escribir("> Jugador llevado al patio");
        }
        if (paso == 4 && g.Finalizado)
        {
            paso++;
            Text("RESULTADOS");
            siguiente = EditorApplication.timeSinceStartup + 2;
        }
        if (paso == 5 && EditorApplication.timeSinceStartup > siguiente)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        if (paso < 5 && t > 120f) { Escribir("TIEMPO AGOTADO"); EditorApplication.isPlaying = false; return; }

        if (EditorApplication.timeSinceStartup < siguiente || g.Finalizado) return;
        siguiente = EditorApplication.timeSinceStartup + 3;

        StringBuilder sb = new StringBuilder();
        sb.Append("t=").Append(t.ToString("F1")).Append(" fase=").Append(g.FaseActual);
        int on = 0, mov = 0, total = 0;
        int[] porPiso = new int[5];
        foreach (NavMeshAgent a in Object.FindObjectsByType<NavMeshAgent>())
        {
            total++;
            if (a.isOnNavMesh) on++;
            if (a.velocity.magnitude > 0.2f) mov++;
            float y = a.transform.position.y;
            if (a.transform.position.x < 0f || a.transform.position.x > 33f || a.transform.position.z < 0f || a.transform.position.z > 15f) porPiso[4]++;
            else porPiso[Mathf.Clamp(Mathf.RoundToInt(y / 3.5f), 0, 3)]++;
        }
        sb.Append(" agentes=").Append(total).Append(" enNavMesh=").Append(on).Append(" moviendose=").Append(mov);
        sb.Append(" porPiso=[").Append(porPiso[0]).Append(',').Append(porPiso[1]).Append(',').Append(porPiso[2]).Append(',').Append(porPiso[3]).Append("] fuera=").Append(porPiso[4]);
        int fuegos = 0, grandes = 0;
        foreach (Fuego f in Object.FindObjectsByType<Fuego>()) { if (f.Encendido) fuegos++; if (f.Encendido && f.EsGrande) grandes++; }
        sb.Append(" fuegos=").Append(fuegos).Append(" grandes=").Append(grandes);
        sb.Append(" niebla=").Append(RenderSettings.fogDensity.ToString("F3"));
        SaludJugador s = Object.FindAnyObjectByType<SaludJugador>();
        sb.Append(" vida=").Append(s.Vida.ToString("F0"));
        int luces = 0, normales = 0;
        foreach (Light l in Object.FindObjectsByType<Light>()) { if (!l.enabled) continue; if (l.name.StartsWith("Emergencia")) luces++; if (l.name == "Luz") normales++; }
        sb.Append(" lucesEmerg=").Append(luces).Append(" lucesNormales=").Append(normales);
        GameObject derr = GameObject.Find("Derrumbe");
        sb.Append(" derrumbe=").Append(derr != null && derr.activeInHierarchy);
        Escribir(sb.ToString());
        Escribir("   HUD: " + g.ResumenHUD().Replace("\n", " | "));
    }

    static void Text(string titulo)
    {
        Escribir("== " + titulo);
        foreach (UnityEngine.UI.Text t in Object.FindObjectsByType<UnityEngine.UI.Text>())
            if (t.transform.parent != null && t.transform.parent.name == "PanelResultados") Escribir(t.text);
    }
}
#endif
