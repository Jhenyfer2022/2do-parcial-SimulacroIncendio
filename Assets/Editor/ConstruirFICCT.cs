#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Construye el simulacro completo de la FICCT dentro de la escena activa:
// edificio de 4 pisos (aulas, laboratorios, escalera), patio de encuentro, 2 salidas,
// 22 personas con NavMesh, 3 personas atrapadas, misiones, fuego, humo, señales e iluminación.
// Menú: Herramientas > FICCT > Construir escenario completo
public static class ConstruirFICCT
{
    // ---------- Medidas del edificio (metros) ----------
    const int PISOS = 4;
    const float H = 3.5f;            // altura de cada piso
    const float LOSA = 0.2f;
    const float MURO = 0.25f;
    const float ANCHO = 33f;         // eje X
    const float FONDO = 15f;         // eje Z
    const float PASILLO_Z0 = 6f, PASILLO_Z1 = 9f;
    const float ALTO_PUERTA = 2.3f;
    const float ANCHO_PUERTA = 1.6f;
    const float ESC_X0 = 24f, ESC_X1 = 31f;   // tramos de escalera
    const float DESC_X0 = 22f, DESC_X1 = 33f; // bloque de escalera con descansos

    const string CARPETA = "Assets/Materiales/FICCT";

    static Transform raiz;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly List<Light> lucesNormales = new List<Light>();
    static readonly List<Light> lucesEmergencia = new List<Light>();
    static readonly List<Light> lucesFijas = new List<Light>();
    static readonly List<Renderer> lamparas = new List<Renderer>();
    static readonly List<SenalSalida> senales = new List<SenalSalida>();
    static TMP_FontAsset fuente;
    static System.Random azar;

    struct Sala { public string nombre; public float x0, x1, z0, z1; public bool norte; public bool lab; public bool oficina; }

    [MenuItem("Herramientas/FICCT/Construir escenario completo")]
    public static void Construir()
    {
        azar = new System.Random(2024);
        mats.Clear(); lucesNormales.Clear(); lucesEmergencia.Clear(); lucesFijas.Clear(); lamparas.Clear(); senales.Clear();
        fuente = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        CrearMateriales();
        ConfigurarAgenteNavMesh();

        // Limpia la versión anterior (la de clase y construcciones previas).
        foreach (string viejo in new[] { "FICCT", "Edificio", "Emergencia", "FICCT_Simulacro" })
        {
            GameObject go = GameObject.Find(viejo);
            if (go != null) Object.DestroyImmediate(go);
        }
        raiz = new GameObject("FICCT").transform;

        Transform edificio = Grupo("Edificio", raiz);
        for (int piso = 0; piso < PISOS; piso++) ConstruirPiso(piso, Grupo("Piso_" + (piso + 1), edificio));
        Caja("Techo", edificio, new Vector3(ANCHO / 2f, PISOS * H - LOSA / 2f, FONDO / 2f), new Vector3(ANCHO + 0.4f, LOSA, FONDO + 0.4f), mats["Techo"]);
        Rotulo(edificio, "FICCT", new Vector3(-0.2f, 6.2f, 7.5f), Vector3.left, 2.6f, Color.white, 14f);
        Rotulo(edificio, "Facultad de Ingeniería en Ciencias de la Computación y Telecomunicaciones", new Vector3(-0.2f, 4.3f, 7.5f), Vector3.left, 0.5f, Color.white, 13f);

        Transform exterior = Grupo("Exterior", raiz);
        Transform patio = ConstruirExterior(exterior);

        // ---------- Sistemas de la emergencia ----------
        Transform emergencia = Grupo("Emergencia", raiz);
        GestorEmergencia gestor = new GameObject("GestorEmergencia").AddComponent<GestorEmergencia>();
        gestor.transform.SetParent(emergencia);
        HumoAmbiente humo = new GameObject("HumoAmbiente").AddComponent<HumoAmbiente>();
        humo.transform.SetParent(emergencia);
        AudioSource sirena = gestor.gameObject.AddComponent<AudioSource>();
        sirena.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        sirena.loop = true; sirena.playOnAwake = false; sirena.volume = 0.35f; sirena.spatialBlend = 0f;

        Transform salidaPrincipal = Punto("Salida_Principal_Exterior", emergencia, new Vector3(-2.5f, 0f, 7.5f));
        Transform salidaEmergencia = Punto("Salida_Emergencia_Exterior", emergencia, new Vector3(35.5f, 0f, 7.5f));
        Transform encuentro = Punto("PuntoEncuentro_Centro", emergencia, patio.position);

        Transform senalesGrupo = Grupo("Senalizacion", emergencia);
        SenalSalida senalPrincipal = CrearSenales(senalesGrupo, out SenalSalida senalPasilloPrincipal);

        LucesAlarma luces = CrearLuces(Grupo("Iluminacion", emergencia));
        PropagadorFuego propagador = CrearFuegos(Grupo("Fuegos", emergencia));
        BloqueoRuta bloqueo = CrearBloqueo(emergencia, salidaPrincipal, salidaEmergencia, new[] { senalPrincipal, senalPasilloPrincipal });

        Transform misiones = Grupo("Misiones", emergencia);
        CrearPulsador(misiones, gestor);
        CrearPuertaAntihumo(misiones, gestor, humo);
        ExtintorJugador extintor = CrearExtintor(misiones);

        PersonaEvacuando[] personas = CrearPersonas(Grupo("Personas_NavMesh", raiz), encuentro, salidaPrincipal, salidaEmergencia);
        PersonaRescatable[] rescatables = CrearRescatables(Grupo("Personas_Atrapadas", raiz), gestor);

        // ---------- Jugador y HUD ----------
        GameObject jugador = GameObject.Find("Jugador");
        ConfigurarJugador(jugador, gestor, extintor);
        GameObject hud = GameObject.Find("HUD");
        ConfigurarHUD(hud, gestor, jugador, out GameObject panelResultados, out Text textoResultados, out Text tituloResultados);

        SerializedObject so = new SerializedObject(gestor);
        so.FindProperty("propagador").objectReferenceValue = propagador;
        so.FindProperty("humo").objectReferenceValue = humo;
        so.FindProperty("luces").objectReferenceValue = luces;
        so.FindProperty("bloqueo").objectReferenceValue = bloqueo;
        so.FindProperty("sirena").objectReferenceValue = sirena;
        Asignar(so.FindProperty("senales"), senales.ToArray());
        Asignar(so.FindProperty("personas"), personas);
        Asignar(so.FindProperty("rescatables"), rescatables);
        so.FindProperty("puntoEncuentro").objectReferenceValue = encuentro;
        so.FindProperty("pantallaResultados").objectReferenceValue = panelResultados;
        so.FindProperty("textoResultados").objectReferenceValue = textoResultados;
        so.FindProperty("tituloResultados").objectReferenceValue = tituloResultados;
        so.ApplyModifiedPropertiesWithoutUndo();

        PuntoEncuentro zona = patio.GetComponent<PuntoEncuentro>();
        Set(zona, "gestor", gestor);

        HornearNavMesh();
        RenderSettings.fog = false;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("FICCT construida: " + personas.Length + " personas con NavMesh, " + rescatables.Length +
                  " atrapadas, " + senales.Count + " señales, " + lucesNormales.Count + " luces normales.");
    }

    [MenuItem("Herramientas/FICCT/Construir y generar ejecutable")]
    public static void ConstruirYGenerarEjecutable()
    {
        Construir();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string carpeta = "Builds/Windows";
        System.IO.Directory.CreateDirectory(carpeta);
        BuildPlayerOptions opciones = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Escenario.unity" },
            locationPathName = carpeta + "/SimulacroFICCT.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport reporte = BuildPipeline.BuildPlayer(opciones);
        if (reporte.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.LogError("No se pudo generar el ejecutable: " + reporte.summary.result);
            EditorApplication.Exit(1);
        }
        Debug.Log("Ejecutable generado: " + carpeta + "/SimulacroFICCT.exe");
        EditorApplication.Exit(0);
    }

    // =====================================================================
    //  EDIFICIO
    // =====================================================================
    static void ConstruirPiso(int piso, Transform p)
    {
        float y = piso * H;
        float yLosa = piso == 0 ? 0.01f : y;   // en planta baja la losa queda apenas sobre el terreno
        float alto = H - LOSA;
        Material muro = mats["Muro"], muroExt = mats["Fachada"], piso_ = mats["Piso"], pasillo = mats["Pasillo"];

        // Losas
        Losa(p, "Losa_Pasillo", 0f, ANCHO, PASILLO_Z0, PASILLO_Z1, yLosa, pasillo);
        Losa(p, "Losa_Sur", 0f, ANCHO, 0f, PASILLO_Z0, yLosa, piso_);
        Losa(p, "Losa_Norte", 0f, DESC_X0, PASILLO_Z1, FONDO, yLosa, piso_);
        Losa(p, "Descanso_Oeste", DESC_X0, ESC_X0, PASILLO_Z1, FONDO, yLosa, pasillo);
        Losa(p, "Descanso_Este", ESC_X1, DESC_X1, PASILLO_Z1, FONDO, yLosa, pasillo);
        // Huecos de la escalera: el tramo que llega a este piso deja la losa abierta.
        bool huecoCarrilA = piso % 2 == 1;                 // llega un tramo por el carril A (z 9-12)
        bool huecoCarrilB = piso % 2 == 0 && piso > 0;     // llega un tramo por el carril B (z 12-15)
        if (!huecoCarrilA) Losa(p, "Losa_Escalera_A", ESC_X0, ESC_X1, PASILLO_Z1, 12f, yLosa, pasillo);
        if (!huecoCarrilB) Losa(p, "Losa_Escalera_B", ESC_X0, ESC_X1, 12f, FONDO, yLosa, pasillo);

        // Fachadas (altura completa del piso)
        MuroX(p, "Fachada_Sur", 0f, -MURO / 2f, ANCHO + MURO / 2f, y, H, muroExt);
        MuroX(p, "Fachada_Norte", FONDO, -MURO / 2f, ANCHO + MURO / 2f, y, H, muroExt);
        MuroZ(p, "Fachada_Oeste", 0f, 0f, FONDO, y, H, muroExt, piso == 0 ? new[] { new Vector3(7.5f, 3f, 2.9f) } : new Vector3[0]);
        MuroZ(p, "Fachada_Este", ANCHO, 0f, FONDO, y, H, muroExt, piso == 0 ? new[] { new Vector3(7.5f, 1.8f, 2.4f) } : new Vector3[0]);

        // Ventanas decorativas (sin collider) en las fachadas largas
        for (float x = 2.5f; x < ANCHO - 1f; x += 3.5f)
        {
            Caja("Ventana_S", p, new Vector3(x, y + 1.9f, -MURO / 2f - 0.02f), new Vector3(2f, 1.3f, 0.04f), mats["Vidrio"], false);
            Caja("Ventana_N", p, new Vector3(x, y + 1.9f, FONDO + MURO / 2f + 0.02f), new Vector3(2f, 1.3f, 0.04f), mats["Vidrio"], false);
        }

        // Pasillo
        MuroX(p, "Muro_Pasillo_Sur", PASILLO_Z0, 0f, ANCHO, y, alto, muro,
            new Vector3(5.5f, ANCHO_PUERTA, ALTO_PUERTA), new Vector3(16.5f, ANCHO_PUERTA, ALTO_PUERTA), new Vector3(27.5f, ANCHO_PUERTA, ALTO_PUERTA));
        MuroX(p, "Muro_Pasillo_Norte", PASILLO_Z1, 0f, ANCHO, y, alto, muro,
            new Vector3(5.5f, ANCHO_PUERTA, ALTO_PUERTA), new Vector3(16.5f, ANCHO_PUERTA, ALTO_PUERTA),
            new Vector3(23f, 2f, 2.7f), new Vector3(32f, 2f, 2.7f));
        // Divisiones entre aulas
        MuroZ(p, "Division_Sur_1", 11f, 0f, PASILLO_Z0, y, alto, muro);
        MuroZ(p, "Division_Sur_2", 22f, 0f, PASILLO_Z0, y, alto, muro);
        MuroZ(p, "Division_Norte_1", 11f, PASILLO_Z1, FONDO, y, alto, muro);
        MuroZ(p, "Division_Norte_2", DESC_X0, PASILLO_Z1, FONDO, y, alto, muro);

        // Escalera: muro entre carriles, barandas en los huecos y tramo hacia el piso siguiente.
        Caja("Muro_Escalera", p, new Vector3((ESC_X0 + ESC_X1) / 2f, y + H / 2f, 12f), new Vector3(ESC_X1 - ESC_X0, H, 0.2f), muro);
        if (huecoCarrilA) Caja("Baranda_A", p, new Vector3(ESC_X0, y + 0.55f, 10.5f), new Vector3(0.1f, 1.1f, 3f), mats["Baranda"]);
        if (huecoCarrilB) Caja("Baranda_B", p, new Vector3(ESC_X1, y + 0.55f, 13.5f), new Vector3(0.1f, 1.1f, 3f), mats["Baranda"]);
        if (piso < PISOS - 1) Tramo(p, piso);
        Rotulo(p, "ESCALERA", new Vector3(27.5f, y + 2.85f, PASILLO_Z1 - MURO / 2f - 0.01f), Vector3.back, 0.6f, Color.white);

        // Aulas y laboratorios
        foreach (Sala sala in SalasDelPiso(piso)) Amueblar(p, sala, y);

        Rotulo(p, "PISO " + (piso + 1), new Vector3(1.5f, y + 2.5f, PASILLO_Z1 - MURO / 2f - 0.01f), Vector3.back, 0.7f, new Color(1f, 0.85f, 0.3f));
    }

    static List<Sala> SalasDelPiso(int piso)
    {
        int n = piso + 1;
        List<Sala> s = new List<Sala>();
        s.Add(new Sala { nombre = "Aula " + n + "10", x0 = 0f, x1 = 11f, z0 = 0f, z1 = PASILLO_Z0 });
        s.Add(new Sala { nombre = "Aula " + n + "11", x0 = 11f, x1 = 22f, z0 = 0f, z1 = PASILLO_Z0 });
        bool lab = piso == 1 || piso == 2;
        s.Add(new Sala { nombre = piso == 1 ? "Laboratorio de Computación" : piso == 2 ? "Laboratorio de Redes" : "Aula " + n + "12",
                         x0 = 22f, x1 = ANCHO, z0 = 0f, z1 = PASILLO_Z0, lab = lab });
        s.Add(new Sala { nombre = "Aula " + n + "20", x0 = 0f, x1 = 11f, z0 = PASILLO_Z1, z1 = FONDO, norte = true });
        // Piso 4: la Oficina del Decano ocupa el lugar del Aula 421.
        if (piso == 3)
            s.Add(new Sala { nombre = "Oficina del Decano", x0 = 11f, x1 = 22f, z0 = PASILLO_Z1, z1 = FONDO, norte = true, oficina = true });
        else
            s.Add(new Sala { nombre = "Aula " + n + "21", x0 = 11f, x1 = 22f, z0 = PASILLO_Z1, z1 = FONDO, norte = true });
        return s;
    }

    static void Amueblar(Transform p, Sala sala, float y)
    {
        Transform t = Grupo(sala.nombre, p);
        float cx = (sala.x0 + sala.x1) / 2f;
        float frente = sala.norte ? sala.z1 - 0.4f : sala.z0 + 0.4f;    // pared de la pizarra
        float dir = sala.norte ? -1f : 1f;                               // hacia la puerta
        if (sala.oficina)
        {
            AmueblarOficinaDecano(t, sala, y);
            return;
        }
        // Pizarra
        Caja("Pizarra", t, new Vector3(cx, y + 1.5f, frente - dir * 0.27f), new Vector3(3.2f, 1.2f, 0.05f), mats["Pizarra"], false);

        if (sala.lab)
        {
            for (int fila = 0; fila < 2; fila++)
            {
                float z = frente + dir * (1.8f + fila * 1.8f);
                foreach (float lado in new[] { -1f, 1f })
                {
                    float x = cx + lado * 2.6f;
                    Caja("Mesa_Lab", t, new Vector3(x, y + 0.375f, z), new Vector3(3.6f, 0.75f, 0.8f), mats["Mesa"]);
                    for (int k = -1; k <= 1; k++)
                        Caja("Monitor", t, new Vector3(x + k * 1.1f, y + 0.98f, z), new Vector3(0.55f, 0.4f, 0.05f), mats["Monitor"], false);
                }
            }
        }
        else
        {
            Caja("Escritorio_Docente", t, new Vector3(cx + 2.5f, y + 0.375f, frente + dir * 1.0f), new Vector3(1.4f, 0.75f, 0.7f), mats["Mesa"]);
            for (int fila = 0; fila < 2; fila++)
            {
                float z = frente + dir * (2.4f + fila * 1.5f);
                foreach (float x in new[] { cx - 3.4f, cx - 1.5f, cx + 1.5f, cx + 3.4f })
                {
                    Caja("Pupitre", t, new Vector3(x, y + 0.375f, z), new Vector3(1.2f, 0.75f, 0.55f), mats["Mesa"]);
                    Caja("Silla", t, new Vector3(x, y + 0.23f, z + dir * 0.55f), new Vector3(0.45f, 0.45f, 0.45f), mats["Silla"]);
                }
            }
        }

        // Rótulo sobre la puerta (del lado del pasillo)
        float zPuerta = sala.norte ? PASILLO_Z1 : PASILLO_Z0;
        Vector3 haciaPasillo = sala.norte ? Vector3.back : Vector3.forward;
        Rotulo(t, sala.nombre, new Vector3(cx, y + 2.6f, zPuerta + haciaPasillo.z * (MURO / 2f + 0.01f)), haciaPasillo, 0.45f,
               sala.lab ? new Color(0.6f, 0.9f, 1f) : Color.white, 4f);

        // Luz normal del aula + lámpara
        LuzNormal(t, new Vector3(cx, y + 2.8f, (sala.z0 + sala.z1) / 2f), 7f, 2.2f);
    }

    // Oficina del Decano (piso 4, x 11-22, z 9-15). Puerta al pasillo en x = 16.5.
    static void AmueblarOficinaDecano(Transform t, Sala sala, float y)
    {
        float cx = (sala.x0 + sala.x1) / 2f;
        Color dorado = new Color(1f, 0.82f, 0.35f);
        Caja("Alfombra", t, new Vector3(cx, y + 0.015f, 12.2f), new Vector3(6.5f, 0.02f, 4.2f), mats["Alfombra"], false);

        // Escritorio del decano, sillón y placa
        Caja("Escritorio_Decano", t, new Vector3(cx, y + 0.4f, 13.2f), new Vector3(2.4f, 0.8f, 1.0f), mats["MaderaOscura"]);
        Caja("Sillon_Decano", t, new Vector3(cx, y + 0.5f, 14.15f), new Vector3(0.75f, 1.0f, 0.6f), mats["Sofa"]);
        Caja("Monitor_Decano", t, new Vector3(cx + 0.7f, y + 1.02f, 13.4f), new Vector3(0.6f, 0.4f, 0.05f), mats["Monitor"], false);
        Caja("Placa_Decano", t, new Vector3(cx, y + 0.88f, 12.72f), new Vector3(0.6f, 0.14f, 0.04f), mats["MaderaOscura"], false);
        Rotulo(t, "DECANO", new Vector3(cx, y + 0.88f, 12.69f), Vector3.back, 0.09f, dorado, 0.6f);

        // Libreros en la pared del fondo, con libros de colores
        Material[] libros = { mats["Bandera"], mats["Corbata"], mats["Planta"], mats["Secretaria"] };
        foreach (float lx in new[] { 12.6f, 20.4f })
        {
            Caja("Librero", t, new Vector3(lx, y + 1.1f, 14.55f), new Vector3(2.2f, 2.2f, 0.5f), mats["MaderaOscura"]);
            for (int fila = 0; fila < 3; fila++)
                Caja("Libros", t, new Vector3(lx, y + 0.55f + fila * 0.6f, 14.28f), new Vector3(1.9f, 0.32f, 0.06f), libros[(fila + (int)lx) % libros.Length], false);
        }

        // Cuadro institucional sobre el escritorio
        Caja("Cuadro", t, new Vector3(cx, y + 2.1f, 14.84f), new Vector3(1.6f, 0.9f, 0.04f), mats["MaderaOscura"], false);
        Rotulo(t, "FICCT", new Vector3(cx, y + 2.1f, 14.81f), Vector3.back, 0.35f, dorado, 1.5f);

        // Sala de espera: sofá y mesa de centro
        Caja("Sofa_Asiento", t, new Vector3(11.65f, y + 0.25f, 11.6f), new Vector3(0.8f, 0.5f, 2.4f), mats["Sofa"]);
        Caja("Sofa_Respaldo", t, new Vector3(11.25f, y + 0.7f, 11.6f), new Vector3(0.2f, 0.9f, 2.4f), mats["Sofa"]);
        Caja("Mesa_Centro", t, new Vector3(13.0f, y + 0.22f, 11.6f), new Vector3(0.8f, 0.44f, 1.4f), mats["MaderaOscura"]);

        // Planta y bandera
        Primitiva(PrimitiveType.Cylinder, "Maceta", t, new Vector3(21.4f, y + 0.25f, 9.7f), new Vector3(0.45f, 0.25f, 0.45f), mats["MaderaOscura"]);
        Primitiva(PrimitiveType.Sphere, "Planta", t, new Vector3(21.4f, y + 0.85f, 9.7f), new Vector3(0.8f, 0.9f, 0.8f), mats["Planta"], false);
        Primitiva(PrimitiveType.Cylinder, "Asta", t, new Vector3(18.6f, y + 1.1f, 14.5f), new Vector3(0.05f, 1.1f, 0.05f), mats["Baranda"], false);
        Caja("Bandera", t, new Vector3(18.95f, y + 1.85f, 14.5f), new Vector3(0.7f, 0.45f, 0.02f), mats["Bandera"], false);

        // Rótulo sobre la puerta
        Rotulo(t, "DECANATO", new Vector3(cx, y + 2.6f, PASILLO_Z1 - (MURO / 2f + 0.01f)), Vector3.back, 0.45f, dorado, 4f);
        LuzNormal(t, new Vector3(cx, y + 2.8f, (sala.z0 + sala.z1) / 2f), 7f, 2.2f);
    }

    static void Tramo(Transform p, int piso)
    {
        // Piso par: sube por el carril A hacia +X. Piso impar: sube por el carril B hacia -X.
        bool carrilA = piso % 2 == 0;
        float zc = carrilA ? 10.55f : 13.45f;
        float ancho = 2.7f;
        float corrida = ESC_X1 - ESC_X0, subida = H;
        float largo = Mathf.Sqrt(corrida * corrida + subida * subida);
        float ang = Mathf.Atan2(subida, corrida) * Mathf.Rad2Deg;
        float y0 = piso * H;
        Transform t = Grupo("Escalera_" + (piso + 1) + "_a_" + (piso + 2), p);

        // Rampa con collider (para el jugador y el NavMesh) y escalones visuales.
        Vector3 medio = new Vector3((ESC_X0 + ESC_X1) / 2f, y0 + subida / 2f, zc);
        Quaternion rot = Quaternion.Euler(0f, 0f, carrilA ? ang : -ang);
        Vector3 normal = rot * Vector3.up;
        GameObject rampa = Caja("Rampa", t, medio - normal * 0.1f, new Vector3(largo + 0.05f, 0.2f, ancho), mats["Escalon"]);
        rampa.transform.rotation = rot;
        rampa.GetComponent<Renderer>().enabled = false;

        int escalones = 14;
        float paso = corrida / escalones, alzada = subida / escalones;
        for (int i = 0; i < escalones; i++)
        {
            float x = carrilA ? ESC_X0 + paso * (i + 0.5f) : ESC_X1 - paso * (i + 0.5f);
            float alturaEscalon = alzada * (i + 1);
            Caja("Escalon_" + (i + 1), t, new Vector3(x, y0 + alturaEscalon / 2f, zc), new Vector3(paso, alturaEscalon, ancho), mats["Escalon"], false);
        }
    }

    // =====================================================================
    //  EXTERIOR: terreno, patio (punto de encuentro), cerco perimetral
    // =====================================================================
    static Transform ConstruirExterior(Transform e)
    {
        const float X0 = -30f, X1 = 46f, Z0 = -14f, Z1 = 29f;
        Caja("Terreno", e, new Vector3((X0 + X1) / 2f, -0.25f, (Z0 + Z1) / 2f), new Vector3(X1 - X0, 0.5f, Z1 - Z0), mats["Terreno"]);
        // Vereda alrededor del edificio
        Caja("Vereda", e, new Vector3(ANCHO / 2f, 0.005f, FONDO / 2f), new Vector3(ANCHO + 6f, 0.01f, FONDO + 6f), mats["Vereda"], false);
        // Patio
        Caja("Patio", e, new Vector3(-14f, 0.006f, 7.5f), new Vector3(22f, 0.01f, 26f), mats["Vereda"], false);
        Caja("Camino_Emergencia", e, new Vector3(ANCHO + 6f, 0.006f, 7.5f), new Vector3(6f, 0.01f, 30f), mats["Vereda"], false);

        // Cerco perimetral: nadie sale del escenario.
        Material cerco = mats["Cerco"];
        Caja("Cerco_Sur", e, new Vector3((X0 + X1) / 2f, 1.25f, Z0), new Vector3(X1 - X0, 2.5f, 0.3f), cerco);
        Caja("Cerco_Norte", e, new Vector3((X0 + X1) / 2f, 1.25f, Z1), new Vector3(X1 - X0, 2.5f, 0.3f), cerco);
        Caja("Cerco_Oeste", e, new Vector3(X0, 1.25f, (Z0 + Z1) / 2f), new Vector3(0.3f, 2.5f, Z1 - Z0), cerco);
        Caja("Cerco_Este", e, new Vector3(X1, 1.25f, (Z0 + Z1) / 2f), new Vector3(0.3f, 2.5f, Z1 - Z0), cerco);

        // Árboles
        Vector3[] arboles = { new Vector3(-24f, 0, -8f), new Vector3(-24f, 0, 23f), new Vector3(-4f, 0, -9f), new Vector3(-4f, 0, 24f),
                              new Vector3(14f, 0, -9f), new Vector3(28f, 0, 23f), new Vector3(42f, 0, -9f), new Vector3(42f, 0, 24f) };
        foreach (Vector3 a in arboles)
        {
            GameObject tronco = Primitiva(PrimitiveType.Cylinder, "Tronco", e, a + Vector3.up * 1.2f, new Vector3(0.35f, 1.2f, 0.35f), mats["Tronco"]);
            Primitiva(PrimitiveType.Sphere, "Copa", tronco.transform.parent, a + Vector3.up * 3.3f, Vector3.one * 2.8f, mats["Copa"], false);
        }

        // Zona del punto de encuentro (trigger)
        GameObject zona = new GameObject("PuntoEncuentro_Patio");
        zona.transform.SetParent(e);
        zona.transform.position = new Vector3(-14f, 0f, 7.5f);
        BoxCollider bc = zona.AddComponent<BoxCollider>();
        bc.isTrigger = true; bc.center = new Vector3(0f, 1.5f, 0f); bc.size = new Vector3(10f, 3f, 10f);
        zona.AddComponent<PuntoEncuentro>();
        Ignorar(zona);
        Caja("Marca_Encuentro", zona.transform, new Vector3(-14f, 0.012f, 7.5f), new Vector3(10f, 0.01f, 10f), mats["Encuentro"], false);
        Caja("Poste_Encuentro", zona.transform, new Vector3(-8.6f, 1.5f, 7.5f), new Vector3(0.15f, 3f, 0.15f), mats["Baranda"]);
        Caja("Cartel_Encuentro", zona.transform, new Vector3(-8.6f, 3.2f, 7.5f), new Vector3(0.08f, 1.2f, 3.2f), mats["Encuentro"]);
        Rotulo(zona.transform, "PUNTO DE\nENCUENTRO", new Vector3(-8.65f, 3.2f, 7.5f), Vector3.left, 0.45f, Color.black);
        Rotulo(zona.transform, "PUNTO DE\nENCUENTRO", new Vector3(-8.55f, 3.2f, 7.5f), Vector3.right, 0.45f, Color.black);
        return zona.transform;
    }

    // =====================================================================
    //  SEÑALES (Shader Graph) E ILUMINACIÓN
    // =====================================================================
    static SenalSalida CrearSenales(Transform g, out SenalSalida pasilloPrincipal)
    {
        SenalSalida principal = Senal(g, "SALIDA", new Vector3(0.3f, 2.75f, 7.5f), Vector3.right, 1.4f);
        Senal(g, "SALIDA DE EMERGENCIA", new Vector3(ANCHO - 0.3f, 2.4f, 7.5f), Vector3.left, 2.4f);
        pasilloPrincipal = Senal(g, "<  SALIDA", new Vector3(12f, 2.9f, 7.5f), Vector3.left, 1.4f);
        Senal(g, "EMERGENCIA  >", new Vector3(12.02f, 2.9f, 7.5f), Vector3.right, 1.4f);
        for (int piso = 0; piso < PISOS; piso++)
        {
            float y = piso * H;
            Senal(g, "ESCALERA - SALIDA", new Vector3(23f, y + 2.85f, PASILLO_Z1 - MURO / 2f - 0.05f), Vector3.back, 1.9f);
            Senal(g, "ESCALERA - SALIDA", new Vector3(32f, y + 2.85f, PASILLO_Z1 - MURO / 2f - 0.05f), Vector3.back, 1.9f);
        }
        return principal;
    }

    static SenalSalida Senal(Transform g, string texto, Vector3 pos, Vector3 haciaLector, float ancho)
    {
        GameObject s = new GameObject("Senal_" + texto.Replace(" ", "").Replace("<", "").Replace(">", ""));
        s.transform.SetParent(g);
        s.transform.position = pos;
        s.transform.rotation = Quaternion.LookRotation(-haciaLector);
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "Panel";
        Object.DestroyImmediate(panel.GetComponent<Collider>());
        panel.transform.SetParent(s.transform, false);
        panel.transform.localScale = new Vector3(ancho, 0.32f, 0.05f);
        panel.GetComponent<Renderer>().sharedMaterial = mats["Senal"];
        TextMeshPro tmp = Texto(s.transform, texto, new Vector3(0f, 0f, -0.03f), 2.2f, new Color(0.02f, 0.1f, 0.03f), ancho);
        tmp.fontStyle = FontStyles.Bold;
        SenalSalida senal = s.AddComponent<SenalSalida>();
        Set(senal, "modelo", panel.GetComponent<Renderer>());
        Set(senal, "texto", tmp);
        senales.Add(senal);
        return senal;
    }

    static void LuzNormal(Transform p, Vector3 pos, float rango, float intensidad)
    {
        Light l = CrearLuz("Luz", p, pos, new Color(1f, 0.96f, 0.88f), rango, intensidad);
        lucesNormales.Add(l);
        GameObject lampara = Caja("Lampara", p, pos + Vector3.up * 0.4f, new Vector3(1.2f, 0.05f, 0.3f), mats["Lampara"], false);
        lamparas.Add(lampara.GetComponent<Renderer>());
    }

    static Light CrearLuz(string nombre, Transform p, Vector3 pos, Color color, float rango, float intensidad)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(p);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color; l.range = rango; l.intensity = intensidad;
        l.shadows = LightShadows.None;
        return l;
    }

    static LucesAlarma CrearLuces(Transform g)
    {
        for (int piso = 0; piso < PISOS; piso++)
        {
            float y = piso * H;
            Transform t = Grupo("Piso_" + (piso + 1), g);
            foreach (float x in new[] { 5.5f, 16.5f, 27.5f }) LuzNormal(t, new Vector3(x, y + 2.8f, 7.5f), 7f, 2f);
            LuzNormal(t, new Vector3(23f, y + 2.8f, 12f), 6f, 1.6f);
            LuzNormal(t, new Vector3(32f, y + 2.8f, 12f), 6f, 1.6f);
            foreach (float x in new[] { 8f, 22f })
                lucesEmergencia.Add(CrearLuz("Emergencia_Roja", t, new Vector3(x, y + 2.9f, 7.5f), new Color(1f, 0.1f, 0.05f), 9f, 3f));
            lucesEmergencia.Add(CrearLuz("Emergencia_Escalera", t, new Vector3(27.5f, y + 2.9f, 12f), new Color(1f, 0.15f, 0.05f), 8f, 2.5f));
            foreach (float x in new[] { 8f, 22f })
                Caja("Baliza", t, new Vector3(x, y + 3.2f, 7.5f), new Vector3(0.25f, 0.12f, 0.25f), mats["Baliza"], false);
        }
        lucesFijas.Add(CrearLuz("Emergencia_Salida_Principal", g, new Vector3(1.5f, 2.6f, 7.5f), new Color(0.2f, 1f, 0.3f), 6f, 2f));
        lucesFijas.Add(CrearLuz("Emergencia_Salida_Emergencia", g, new Vector3(ANCHO - 1.5f, 2.4f, 7.5f), new Color(0.2f, 1f, 0.3f), 6f, 2f));

        LucesAlarma luces = g.gameObject.AddComponent<LucesAlarma>();
        SerializedObject so = new SerializedObject(luces);
        Asignar(so.FindProperty("luces"), lucesEmergencia.ToArray());
        Asignar(so.FindProperty("lucesFijas"), lucesFijas.ToArray());
        Asignar(so.FindProperty("lucesNormales"), lucesNormales.ToArray());
        Asignar(so.FindProperty("lamparas"), lamparas.ToArray());
        so.FindProperty("lamparaApagada").objectReferenceValue = mats["LamparaApagada"];
        GameObject sol = GameObject.Find("Directional Light");
        if (sol != null) so.FindProperty("sol").objectReferenceValue = sol.GetComponent<Light>();
        so.ApplyModifiedPropertiesWithoutUndo();
        return luces;
    }

    // =====================================================================
    //  FUEGO, DERRUMBE Y MISIONES
    // =====================================================================
    static Fuego CrearFuego(Transform g, string nombre, Vector3 pos, bool grande, float escala, Vector3 zona)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
        go.name = nombre;
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * escala;
        BoxCollider bc = go.GetComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.center = new Vector3(0f, zona.y / 2f, 0f);
        bc.size = zona;
        NavMeshObstacle obs = go.GetComponent<NavMeshObstacle>();
        obs.shape = NavMeshObstacleShape.Box;
        obs.center = bc.center; obs.size = zona * 1.2f; obs.carving = true;
        Fuego f = go.GetComponent<Fuego>();
        SerializedObject so = new SerializedObject(f);
        so.FindProperty("esGrande").boolValue = grande;
        so.FindProperty("obstaculo").objectReferenceValue = obs;
        so.FindProperty("escalaMaxima").floatValue = grande ? 1.6f : 2.2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        Ignorar(go);
        return f;
    }

    static PropagadorFuego CrearFuegos(Transform g)
    {
        // Orden de aparición: laboratorio (origen) -> pasillo -> piso de arriba -> piso de abajo -> otra aula.
        Fuego[] fuegos =
        {
            CrearFuego(g, "Fuego_Origen_LabRedes", new Vector3(27.5f, 2 * H, 2.6f), true, 1.6f, new Vector3(2.5f, 2f, 2.5f)),
            CrearFuego(g, "Fuego_Pasillo_P3", new Vector3(19.5f, 2 * H, 7.0f), false, 1f, new Vector3(1.4f, 2f, 1.4f)),
            CrearFuego(g, "Fuego_Aula412", new Vector3(27.5f, 3 * H, 3f), true, 1.6f, new Vector3(2.5f, 2f, 2.5f)),
            CrearFuego(g, "Fuego_Pasillo_P2", new Vector3(14f, 1 * H, 8.0f), false, 1f, new Vector3(1.4f, 2f, 1.4f)),
            CrearFuego(g, "Fuego_Aula321", new Vector3(18.5f, 2 * H, 12.5f), false, 1f, new Vector3(1.4f, 2f, 1.4f)),
        };
        PropagadorFuego prop = g.gameObject.AddComponent<PropagadorFuego>();
        SerializedObject so = new SerializedObject(prop);
        Asignar(so.FindProperty("fuegos"), fuegos);
        so.ApplyModifiedPropertiesWithoutUndo();
        foreach (Fuego f in fuegos) f.gameObject.SetActive(false);
        return prop;
    }

    static BloqueoRuta CrearBloqueo(Transform g, Transform salidaPrincipal, Transform salidaEmergencia, SenalSalida[] senalesAfectadas)
    {
        GameObject raizBloqueo = new GameObject("BloqueoRuta_SalidaPrincipal");
        raizBloqueo.transform.SetParent(g);
        GameObject derrumbe = new GameObject("Derrumbe");
        derrumbe.transform.SetParent(raizBloqueo.transform);
        derrumbe.transform.position = new Vector3(4f, 0f, 7.5f);
        // Escombros
        for (int i = 0; i < 9; i++)
        {
            Vector3 pos = new Vector3(4f + (float)(azar.NextDouble() - 0.5) * 1.6f, 0.4f + (i % 3) * 0.7f, 6.4f + (i % 4) * 0.75f);
            GameObject e = Caja("Escombro", derrumbe.transform, pos, new Vector3(1.1f, 0.6f, 0.9f), mats["Escombro"], false);
            e.transform.rotation = Quaternion.Euler((float)azar.NextDouble() * 40f, (float)azar.NextDouble() * 90f, (float)azar.NextDouble() * 30f);
        }
        Caja("Viga_Caida", derrumbe.transform, new Vector3(4f, 1.6f, 7.5f), new Vector3(0.4f, 0.4f, 3.4f), mats["Escombro"], false)
            .transform.rotation = Quaternion.Euler(25f, 0f, 20f);
        BoxCollider bc = derrumbe.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 1.65f, 0f); bc.size = new Vector3(2.2f, 3.3f, 3f);
        NavMeshObstacle obs = derrumbe.AddComponent<NavMeshObstacle>();
        obs.shape = NavMeshObstacleShape.Box; obs.center = bc.center; obs.size = new Vector3(2.6f, 3.3f, 3.2f);
        obs.carving = true; obs.carveOnlyStationary = false;
        Fuego fuego = CrearFuego(derrumbe.transform, "Fuego_Derrumbe", new Vector3(5.6f, 0f, 7.5f), true, 1.2f, new Vector3(1.2f, 2f, 3f));
        fuego.gameObject.SetActive(false);

        BloqueoRuta b = raizBloqueo.AddComponent<BloqueoRuta>();
        SerializedObject so = new SerializedObject(b);
        so.FindProperty("obstaculo").objectReferenceValue = obs;
        so.FindProperty("derrumbe").objectReferenceValue = derrumbe;
        so.FindProperty("fuegoDerrumbe").objectReferenceValue = fuego;
        Asignar(so.FindProperty("senalesBloqueadas"), senalesAfectadas);
        so.FindProperty("salidaBloqueada").objectReferenceValue = salidaPrincipal;
        so.FindProperty("salidaAlternativa").objectReferenceValue = salidaEmergencia;
        so.ApplyModifiedPropertiesWithoutUndo();
        Ignorar(raizBloqueo);
        derrumbe.SetActive(false);
        return b;
    }

    static void CrearPulsador(Transform g, GestorEmergencia gestor)
    {
        float y = 2 * H;
        GameObject caja = Caja("PulsadorAlarma", g, new Vector3(3f, y + 1.4f, PASILLO_Z1 - MURO / 2f - 0.06f), new Vector3(0.3f, 0.3f, 0.12f), mats["Alarma"]);
        GameObject boton = Caja("Boton", caja.transform, caja.transform.position + Vector3.back * 0.07f, new Vector3(0.12f, 0.12f, 0.04f), mats["Boton"], false);
        Rotulo(caja.transform, "ALARMA\nDE INCENDIO", caja.transform.position + Vector3.up * 0.35f + Vector3.back * 0.01f, Vector3.back, 0.11f, new Color(1f, 0.3f, 0.25f), 1.2f);
        PulsadorAlarma p = caja.AddComponent<PulsadorAlarma>();
        Set(p, "gestor", gestor);
        Set(p, "boton", boton.GetComponent<Renderer>());
        Set(p, "materialActivado", mats["BotonActivado"]);
    }

    static void CrearPuertaAntihumo(Transform g, GestorEmergencia gestor, HumoAmbiente humo)
    {
        // Puerta corrediza del Laboratorio de Redes (piso 3). Abierta, la hoja queda dentro del muro.
        float y = 2 * H;
        GameObject puerta = new GameObject("PuertaAntihumo_LabRedes");
        puerta.transform.SetParent(g);
        puerta.transform.position = new Vector3(27.5f, y, PASILLO_Z0);
        GameObject hoja = Caja("Hoja", puerta.transform, new Vector3(27.5f + 1.7f, y + ALTO_PUERTA / 2f, PASILLO_Z0), new Vector3(ANCHO_PUERTA, ALTO_PUERTA, 0.08f), mats["Puerta"]);
        GameObject manija = Caja("Pulsador_Cierre", puerta.transform, new Vector3(27.5f - 1.3f, y + 1.3f, PASILLO_Z0 + MURO / 2f + 0.06f), new Vector3(0.3f, 0.4f, 0.1f), mats["Puerta"]);
        Rotulo(puerta.transform, "PUERTA\nANTIHUMO", manija.transform.position + Vector3.up * 0.45f + Vector3.forward * 0.06f, Vector3.forward, 0.11f, new Color(1f, 0.8f, 0.2f), 1.2f);
        NavMeshObstacle obs = hoja.AddComponent<NavMeshObstacle>();
        obs.shape = NavMeshObstacleShape.Box; obs.size = new Vector3(1f, 1f, 3f); obs.carving = true;
        PuertaHumo ph = puerta.AddComponent<PuertaHumo>();
        SerializedObject so = new SerializedObject(ph);
        so.FindProperty("gestor").objectReferenceValue = gestor;
        so.FindProperty("hoja").objectReferenceValue = hoja.transform;
        so.FindProperty("obstaculo").objectReferenceValue = obs;
        so.FindProperty("humo").objectReferenceValue = humo;
        so.FindProperty("desplazamientoCierre").vector3Value = new Vector3(-1.7f, 0f, 0f);
        so.ApplyModifiedPropertiesWithoutUndo();
        Ignorar(puerta);
    }

    static ExtintorJugador CrearExtintor(Transform g)
    {
        float y = 2 * H;
        GameObject ext = new GameObject("Extintor");
        ext.transform.SetParent(g);
        ext.transform.position = new Vector3(8f, y + 0.3f, PASILLO_Z1 - MURO / 2f - 0.25f);
        Primitiva(PrimitiveType.Cylinder, "Cuerpo", ext.transform, ext.transform.position, new Vector3(0.22f, 0.3f, 0.22f), mats["Alarma"]);
        Primitiva(PrimitiveType.Cylinder, "Boquilla", ext.transform, ext.transform.position + new Vector3(0f, 0.38f, 0f), new Vector3(0.06f, 0.1f, 0.06f), mats["Monitor"], false);
        // Espuma
        GameObject espumaGo = new GameObject("Espuma");
        espumaGo.transform.SetParent(ext.transform, false);
        espumaGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        espumaGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = espumaGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false; main.loop = true; main.startLifetime = 0.55f; main.startSpeed = 9f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f); main.startColor = new Color(0.95f, 0.97f, 1f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.3f;
        ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = 120f;
        ParticleSystem.ShapeModule sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.03f;
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.5f));
        // Apunta hacia adelante de la cámara cuando está en la mano.
        espumaGo.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
        espumaGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat");

        ExtintorJugador ej = ext.AddComponent<ExtintorJugador>();
        Set(ej, "espuma", ps);
        Ignorar(ext);
        Rotulo(g, "EXTINTOR", new Vector3(8f, y + 1.3f, PASILLO_Z1 - MURO / 2f - 0.01f), Vector3.back, 0.22f, new Color(1f, 0.3f, 0.25f));
        return ej;
    }

    // =====================================================================
    //  PERSONAS
    // =====================================================================
    static List<Transform> PuntosDelPiso(int piso, Transform g)
    {
        float y = piso * H;
        List<Transform> pts = new List<Transform>();
        foreach (float x in new[] { 3f, 10f, 18f, 23f }) pts.Add(Punto("Pasillo", g, new Vector3(x, y, 7.5f)));
        foreach (Sala s in SalasDelPiso(piso))
        {
            float cx = (s.x0 + s.x1) / 2f;
            float cerca = s.norte ? s.z0 + 1.0f : s.z1 - 1.0f;   // junto a la puerta, dentro del aula
            float frente = s.norte ? s.z1 - 1.3f : s.z0 + 1.3f;  // junto a la pizarra
            pts.Add(Punto(s.nombre + "_Puerta", g, new Vector3(cx, y, cerca)));
            pts.Add(Punto(s.nombre + "_Frente", g, new Vector3(cx + (s.lab ? 0f : -2f), y, frente)));
        }
        return pts;
    }

    static PersonaEvacuando[] CrearPersonas(Transform g, Transform encuentro, Transform salidaPrincipal, Transform salidaEmergencia)
    {
        int[] porPiso = { 6, 6, 5, 5 };
        Color[] ropa = { new Color(0.2f, 0.4f, 0.85f), new Color(0.85f, 0.75f, 0.2f), new Color(0.3f, 0.7f, 0.35f),
                         new Color(0.6f, 0.3f, 0.7f), new Color(0.15f, 0.15f, 0.2f), new Color(0.9f, 0.9f, 0.9f), new Color(0.75f, 0.35f, 0.2f) };
        List<PersonaEvacuando> lista = new List<PersonaEvacuando>();
        Transform puntos = Grupo("PuntosActividad", g);
        int n = 0;
        for (int piso = 0; piso < PISOS; piso++)
        {
            List<Transform> pts = PuntosDelPiso(piso, Grupo("Piso_" + (piso + 1), puntos));
            for (int i = 0; i < porPiso[piso]; i++)
            {
                n++;
                bool desorientada = (piso == 1 && i == 0) || (piso == 3 && i == 0);
                Transform inicio = pts[4 + (i * 2) % (pts.Count - 4)];
                Vector3 pos = inicio.position + new Vector3((float)(azar.NextDouble() - 0.5), 0f, (float)(azar.NextDouble() - 0.5));
                Material m = desorientada ? mats["Desorientada"] : MaterialRopa(ropa[n % ropa.Length], n % ropa.Length);
                GameObject go = CrearCuerpo("Persona_" + n.ToString("00") + (desorientada ? "_Desorientada" : ""), g, pos, m, out Transform modelo);

                NavMeshAgent ag = go.AddComponent<NavMeshAgent>();
                ag.radius = 0.3f; ag.height = 1.75f; ag.acceleration = 10f; ag.angularSpeed = 360f;
                ag.stoppingDistance = 0.2f; ag.avoidancePriority = 30 + (n * 7) % 60;
                ag.enabled = false;   // se activa en Start, cuando el NavMesh ya está cargado

                PersonaEvacuando pe = go.AddComponent<PersonaEvacuando>();
                SerializedObject so = new SerializedObject(pe);
                so.FindProperty("puntoEncuentro").objectReferenceValue = encuentro;
                so.FindProperty("cuerpo").objectReferenceValue = modelo;
                Asignar(so.FindProperty("puntosActividad"), pts.ToArray());
                // Ruta variada: ~1 de cada 3 prefiere la salida de emergencia.
                bool porEmergencia = n % 3 == 0;
                Asignar(so.FindProperty("rutaEvacuacion"), new[] { porEmergencia ? salidaEmergencia : salidaPrincipal });
                so.FindProperty("velocidadMin").floatValue = 0.8f + (float)azar.NextDouble() * 0.4f;
                so.FindProperty("velocidadMax").floatValue = 1.3f + (float)azar.NextDouble() * 0.5f;
                so.FindProperty("velocidadEvacuacion").floatValue = 2.2f + (float)azar.NextDouble() * 2.4f;
                so.FindProperty("retrasoReaccion").floatValue = 0.3f + (float)azar.NextDouble() * 4f;
                so.FindProperty("desorientada").boolValue = desorientada;
                if (desorientada)
                {
                    TextMeshPro signo = Texto(go.transform, "?", new Vector3(0f, 2.15f, 0f), 6f, new Color(1f, 0.9f, 0.1f), 1f);
                    signo.gameObject.AddComponent<MirarCamara>();
                    so.FindProperty("indicador").objectReferenceValue = signo.gameObject;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                lista.Add(pe);
            }
        }
        return lista.ToArray();
    }

    static PersonaRescatable[] CrearRescatables(Transform g, GestorEmergencia gestor)
    {
        // Cada persona rescatada suma puntos al llegar con el jugador al patio.
        (string nombre, string desc, string rol, Vector3 pos, int puntos, string ropa, string piel, string estilo)[] datos =
        {
            ("Atrapada_Aula420", "un estudiante atrapado", "Estudiante", new Vector3(5.5f, 3 * H, 13.6f), 20, "Rescatable", "Piel", ""),
            ("Herida_LabComputacion", "una docente herida", "Docente", new Vector3(27.5f, 1 * H, 4.9f), 40, "Rescatable", "Piel", ""),
            ("Atrapada_Aula311", "una estudiante atrapada", "Estudiante", new Vector3(14.5f, 2 * H, 1.3f), 20, "Rescatable", "Piel", ""),
            // Nuevos personajes
            ("Decano_Oficina", "al Decano", "Decano", new Vector3(19.5f, 3 * H, 12.3f), 100, "CamisaBlanca", "PielMorena", "decano"),
            ("Secretaria_Decanato", "a la secretaria del Decanato", "Secretaria", new Vector3(14.2f, 3 * H, 10.0f), 30, "Secretaria", "Piel", "secretaria"),
            ("Docente_Moreno_Aula221", "al docente del Aula 221", "Docente", new Vector3(16.5f, 1 * H, 12.95f), 50, "CamisaDocente", "PielMorena", "docente"),
        };
        List<PersonaRescatable> lista = new List<PersonaRescatable>();
        foreach (var d in datos)
        {
            GameObject go = CrearCuerpo(d.nombre, g, d.pos, mats[d.ropa], out Transform modelo, mats[d.piel]);
            Accesorios(modelo, d.estilo);
            NavMeshAgent ag = go.AddComponent<NavMeshAgent>();
            ag.radius = 0.3f; ag.height = 1.75f; ag.speed = 3.4f; ag.acceleration = 12f; ag.stoppingDistance = 1.8f;
            ag.avoidancePriority = 20;
            ag.enabled = false;
            bool decano = d.estilo == "decano";
            string etiqueta = "¡AYUDA!\n<size=55%>" + d.rol + " · " + d.puntos + " pts</size>";
            TextMeshPro ayuda = Texto(go.transform, etiqueta, new Vector3(0f, 2.1f, 0f), 3f,
                                      decano ? new Color(1f, 0.82f, 0.25f) : new Color(1f, 0.25f, 0.2f), 2.5f);
            ayuda.gameObject.AddComponent<MirarCamara>();
            PersonaRescatable pr = go.AddComponent<PersonaRescatable>();
            SerializedObject so = new SerializedObject(pr);
            so.FindProperty("gestor").objectReferenceValue = gestor;
            so.FindProperty("modelo").objectReferenceValue = modelo;
            so.FindProperty("indicador").objectReferenceValue = ayuda.gameObject;
            so.FindProperty("descripcion").stringValue = d.desc;
            so.FindProperty("rol").stringValue = d.rol;
            so.FindProperty("puntos").intValue = d.puntos;
            so.FindProperty("esDecano").boolValue = decano;
            so.ApplyModifiedPropertiesWithoutUndo();
            lista.Add(pr);
        }
        return lista.ToArray();
    }

    // Rasgos físicos de los personajes especiales (todos sin collider).
    static void Accesorios(Transform modelo, string estilo)
    {
        // Las posiciones son locales al cuerpo (z+ = hacia donde mira).
        void Parte(PrimitiveType tipo, string nombre, Vector3 local, Vector3 tam, Material m)
        {
            GameObject go = Primitiva(tipo, nombre, modelo, modelo.TransformPoint(local), tam, m, false);
            go.transform.rotation = modelo.rotation;
        }
        switch (estilo)
        {
            case "decano":
                // Moreno, cabello negro, camisa blanca y pantalón gris.
                Parte(PrimitiveType.Sphere, "Cabello", new Vector3(0f, 1.7f, -0.01f), new Vector3(0.33f, 0.15f, 0.33f), mats["Cabello"]);
                Parte(PrimitiveType.Cylinder, "Pantalon", new Vector3(0f, 0.42f, 0f), new Vector3(0.52f, 0.42f, 0.52f), mats["PantalonGris"]);
                Parte(PrimitiveType.Cube, "Cuello", new Vector3(0f, 1.36f, 0.2f), new Vector3(0.2f, 0.06f, 0.06f), mats["CamisaBlanca"]);
                break;
            case "docente":
                // Docente moreno: piel morena, cabello negro corto, camisa y pantalón azul oscuro (sin corbata).
                Parte(PrimitiveType.Sphere, "Cabello", new Vector3(0f, 1.7f, -0.01f), new Vector3(0.33f, 0.15f, 0.33f), mats["Cabello"]);
                Parte(PrimitiveType.Cylinder, "Pantalon", new Vector3(0f, 0.42f, 0f), new Vector3(0.52f, 0.42f, 0.52f), mats["PantalonAzul"]);
                Parte(PrimitiveType.Cube, "Cuello", new Vector3(0f, 1.36f, 0.2f), new Vector3(0.2f, 0.06f, 0.06f), mats["CamisaDocente"]);
                break;
            case "secretaria":
                // Cabello largo recogido.
                Parte(PrimitiveType.Sphere, "Cabello", new Vector3(0f, 1.66f, -0.04f), new Vector3(0.36f, 0.28f, 0.36f), mats["Cabello"]);
                Parte(PrimitiveType.Sphere, "Mono", new Vector3(0f, 1.65f, -0.2f), Vector3.one * 0.14f, mats["Cabello"]);
                break;
        }
    }

    static GameObject CrearCuerpo(string nombre, Transform g, Vector3 pos, Material ropa, out Transform modelo, Material piel = null)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(g);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, (float)azar.NextDouble() * 360f, 0f);
        GameObject m = new GameObject("Modelo");
        m.transform.SetParent(go.transform, false);
        Primitiva(PrimitiveType.Capsule, "Cuerpo", m.transform, go.transform.position + Vector3.up * 0.75f, new Vector3(0.5f, 0.75f, 0.5f), ropa);
        Primitiva(PrimitiveType.Sphere, "Cabeza", m.transform, go.transform.position + Vector3.up * 1.6f, Vector3.one * 0.32f, piel != null ? piel : mats["Piel"]);
        Ignorar(go);
        modelo = m.transform;
        return go;
    }

    // =====================================================================
    //  JUGADOR Y HUD
    // =====================================================================
    static void ConfigurarJugador(GameObject jugador, GestorEmergencia gestor, ExtintorJugador extintor)
    {
        // Empieza en el Aula 320 (piso 3), mirando hacia la puerta.
        ControladorPrimeraPersona cpp = jugador.GetComponent<ControladorPrimeraPersona>();
        jugador.transform.SetPositionAndRotation(new Vector3(5.5f, 2 * H + 0.05f, 10.6f), Quaternion.Euler(0f, 180f, 0f));
        Ignorar(jugador);
        Set(jugador.GetComponent<SaludJugador>(), "gestor", gestor);
        SerializedObject salud = new SerializedObject(jugador.GetComponent<SaludJugador>());
        salud.FindProperty("danoHumoDePie").floatValue = 3f;
        salud.FindProperty("danoHumoAgachado").floatValue = 0.8f;
        salud.ApplyModifiedPropertiesWithoutUndo();
        LimiteEscenario lim = jugador.GetComponent<LimiteEscenario>();
        SerializedObject sl = new SerializedObject(lim);
        sl.FindProperty("limites").boundsValue = new Bounds(new Vector3(8f, 8f, 7.5f), new Vector3(80f, 24f, 48f));
        sl.ApplyModifiedPropertiesWithoutUndo();
        Camera cam = jugador.GetComponentInChildren<Camera>();
        cam.nearClipPlane = 0.05f;
        Set(extintor, "camara", cam);
        if (jugador.GetComponent<JugadorInteraccion>() == null) jugador.AddComponent<JugadorInteraccion>();
        Set(jugador.GetComponent<JugadorInteraccion>(), "camara", cam);
    }

    static void ConfigurarHUD(GameObject hud, GestorEmergencia gestor, GameObject jugador, out GameObject panel, out Text texto, out Text titulo)
    {
        foreach (string viejo in new[] { "Mira", "TextoInteraccion", "PanelMisiones", "Aviso", "PanelResultados" })
        {
            Transform t = hud.transform.Find(viejo);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        CanvasScaler cs = hud.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;

        Text mira = TextoUI(hud.transform, "Mira", "+", font, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
        mira.color = new Color(1f, 1f, 1f, 0.8f);
        Text ayuda = TextoUI(hud.transform, "TextoInteraccion", "", font, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(900f, 50f));
        Sombra(ayuda);

        GameObject fondo = new GameObject("PanelMisiones", typeof(RectTransform), typeof(Image));
        fondo.transform.SetParent(hud.transform, false);
        RectTransform rf = fondo.GetComponent<RectTransform>();
        rf.anchorMin = rf.anchorMax = rf.pivot = new Vector2(0f, 1f);
        rf.anchoredPosition = new Vector2(20f, -90f); rf.sizeDelta = new Vector2(620f, 300f);
        fondo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
        Text estado = TextoUI(fondo.transform, "Texto", "", font, 22, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(600f, 290f));
        estado.rectTransform.pivot = new Vector2(0f, 1f);
        estado.supportRichText = true;

        Text aviso = TextoUI(hud.transform, "Aviso", "", font, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 60f));
        aviso.color = new Color(1f, 0.85f, 0.3f);
        Sombra(aviso);

        // Pantalla de resultados
        panel = new GameObject("PanelResultados", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(hud.transform, false);
        RectTransform rp = panel.GetComponent<RectTransform>();
        rp.anchorMin = Vector2.zero; rp.anchorMax = Vector2.one; rp.offsetMin = rp.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 0.88f);
        titulo = TextoUI(panel.transform, "Titulo", "SIMULACRO", font, 64, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1400f, 100f));
        titulo.fontStyle = FontStyle.Bold;
        texto = TextoUI(panel.transform, "Resultados", "", font, 29, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1400f, 500f));
        GameObject boton = new GameObject("BotonReiniciar", typeof(RectTransform), typeof(Image), typeof(Button));
        boton.transform.SetParent(panel.transform, false);
        RectTransform rb = boton.GetComponent<RectTransform>();
        rb.anchorMin = rb.anchorMax = new Vector2(0.5f, 0.5f); rb.anchoredPosition = new Vector2(0f, -330f); rb.sizeDelta = new Vector2(360f, 80f);
        boton.GetComponent<Image>().color = new Color(0.85f, 0.25f, 0.15f);
        Text tb = TextoUI(boton.transform, "Texto", "REINICIAR (R)", font, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 80f));
        tb.fontStyle = FontStyle.Bold;
        Button b = boton.GetComponent<Button>();
        UnityEventTools.AddPersistentListener(b.onClick, gestor.Reiniciar);
        panel.SetActive(false);

        // El mensaje final antiguo (TMP) se reemplaza por la pantalla de resultados.
        Transform viejoMensaje = hud.transform.Find("MensajeFinal");
        if (viejoMensaje != null) viejoMensaje.gameObject.SetActive(false);
        Set(jugador.GetComponent<SaludJugador>(), "mensajeFinal", panel);
        Set(jugador.GetComponent<JugadorInteraccion>(), "textoAyuda", ayuda);

        HUDSimulacro h = hud.GetComponent<HUDSimulacro>();
        if (h == null) h = hud.AddComponent<HUDSimulacro>();
        Set(h, "gestor", gestor);
        Set(h, "textoEstado", estado);
        Set(h, "textoAviso", aviso);

        // La pantalla roja no debe bloquear los clics del botón.
        Transform roja = hud.transform.Find("PantallaRoja");
        if (roja != null) roja.GetComponent<Image>().raycastTarget = false;
        // Orden: la pantalla de resultados queda encima de todo.
        panel.transform.SetAsLastSibling();
    }

    static Text TextoUI(Transform p, string nombre, string contenido, Font f, int tam, TextAnchor anc, Vector2 ancla, Vector2 pos, Vector2 tamano)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(p, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = ancla; r.anchoredPosition = pos; r.sizeDelta = tamano;
        Text t = go.GetComponent<Text>();
        t.font = f; t.fontSize = tam; t.alignment = anc; t.color = Color.white; t.text = contenido;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    static void Sombra(Text t)
    {
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.9f);
        o.effectDistance = new Vector2(2f, -2f);
    }

    // =====================================================================
    //  NAVMESH
    // =====================================================================
    static void ConfigurarAgenteNavMesh()
    {
        Object ajustes = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0];
        SerializedObject so = new SerializedObject(ajustes);
        SerializedProperty s = so.FindProperty("m_Settings").GetArrayElementAtIndex(0);
        s.FindPropertyRelative("agentRadius").floatValue = 0.3f;
        s.FindPropertyRelative("agentHeight").floatValue = 1.75f;
        s.FindPropertyRelative("agentClimb").floatValue = 0.35f;
        s.FindPropertyRelative("agentSlope").floatValue = 40f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Herramientas/FICCT/Hornear NavMesh")]
    public static void HornearNavMesh()
    {
        GameObject r = GameObject.Find("FICCT");
        NavMeshSurface surf = r.GetComponent<NavMeshSurface>();
        if (surf == null) surf = r.AddComponent<NavMeshSurface>();
        surf.collectObjects = CollectObjects.Children;
        surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surf.agentTypeID = 0;
        surf.overrideVoxelSize = true; surf.voxelSize = 0.1f;
        surf.BuildNavMesh();
        string carpeta = "Assets/Scenes/Escenario";
        if (!AssetDatabase.IsValidFolder(carpeta)) AssetDatabase.CreateFolder("Assets/Scenes", "Escenario");
        string ruta = carpeta + "/NavMesh-FICCT.asset";
        AssetDatabase.DeleteAsset(ruta);
        AssetDatabase.CreateAsset(surf.navMeshData, ruta);
        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(surf);
    }

    static void Ignorar(GameObject go)
    {
        NavMeshModifier mod = go.GetComponent<NavMeshModifier>();
        if (mod == null) mod = go.AddComponent<NavMeshModifier>();
        mod.ignoreFromBuild = true;
    }

    // =====================================================================
    //  MATERIALES Y PRIMITIVAS
    // =====================================================================
    static void CrearMateriales()
    {
        if (!AssetDatabase.IsValidFolder(CARPETA)) AssetDatabase.CreateFolder("Assets/Materiales", "FICCT");
        Lit("Muro", new Color(0.86f, 0.84f, 0.78f));
        Lit("Fachada", new Color(0.62f, 0.2f, 0.16f));     // ladrillo
        Lit("Piso", new Color(0.55f, 0.53f, 0.5f));
        Lit("Pasillo", new Color(0.42f, 0.44f, 0.47f));
        Lit("Techo", new Color(0.35f, 0.35f, 0.37f));
        Lit("Escalon", new Color(0.6f, 0.6f, 0.62f));
        Lit("Baranda", new Color(0.25f, 0.27f, 0.3f), 0.6f);
        Lit("Pizarra", new Color(0.95f, 0.96f, 0.97f));
        Lit("Mesa", new Color(0.55f, 0.38f, 0.22f));
        Lit("Silla", new Color(0.15f, 0.2f, 0.35f));
        Lit("Monitor", new Color(0.05f, 0.05f, 0.06f));
        Lit("Terreno", new Color(0.33f, 0.45f, 0.23f));
        Lit("Vereda", new Color(0.68f, 0.66f, 0.62f));
        Lit("Cerco", new Color(0.4f, 0.4f, 0.42f));
        Lit("Tronco", new Color(0.35f, 0.24f, 0.15f));
        Lit("Copa", new Color(0.2f, 0.45f, 0.18f));
        Lit("Encuentro", new Color(0.1f, 0.75f, 0.25f), 0f, new Color(0.05f, 0.4f, 0.1f));
        Lit("Vidrio", new Color(0.35f, 0.5f, 0.6f), 0.8f);
        Lit("Escombro", new Color(0.4f, 0.36f, 0.32f));
        Lit("Alarma", new Color(0.8f, 0.05f, 0.05f));
        Lit("Boton", new Color(1f, 0.2f, 0.1f), 0f, new Color(1.5f, 0.1f, 0.05f));
        Lit("BotonActivado", new Color(0.2f, 1f, 0.3f), 0f, new Color(0.2f, 1.5f, 0.3f));
        Lit("Puerta", new Color(0.75f, 0.55f, 0.15f));
        Lit("Piel", new Color(0.85f, 0.65f, 0.5f));
        Lit("Rescatable", new Color(1f, 0.45f, 0.1f));
        // Personajes con puntaje y oficina del decano
        Lit("PielMorena", new Color(0.42f, 0.27f, 0.17f));
        Lit("Cabello", new Color(0.06f, 0.05f, 0.05f));
        Lit("CabelloCanoso", new Color(0.72f, 0.72f, 0.74f));
        Lit("Traje", new Color(0.12f, 0.13f, 0.18f));
        Lit("CamisaBlanca", new Color(0.92f, 0.92f, 0.88f));
        Lit("PantalonGris", new Color(0.38f, 0.39f, 0.42f));
        Lit("CamisaDocente", new Color(0.13f, 0.2f, 0.42f));
        Lit("PantalonAzul", new Color(0.05f, 0.08f, 0.2f));
        Lit("Secretaria", new Color(0.75f, 0.2f, 0.35f));
        Lit("Corbata", new Color(0.7f, 0.08f, 0.08f));
        Lit("Lentes", new Color(0.05f, 0.05f, 0.05f), 0.6f);
        Lit("MaderaOscura", new Color(0.3f, 0.17f, 0.08f));
        Lit("Alfombra", new Color(0.45f, 0.08f, 0.1f));
        Lit("Sofa", new Color(0.18f, 0.12f, 0.1f));
        Lit("Planta", new Color(0.15f, 0.5f, 0.2f));
        Lit("Bandera", new Color(0.1f, 0.35f, 0.8f));
        Lit("Desorientada", new Color(0.95f, 0.85f, 0.2f));
        Lit("Lampara", Color.white, 0f, new Color(2f, 1.95f, 1.8f));
        Lit("LamparaApagada", new Color(0.3f, 0.3f, 0.3f));
        Lit("Baliza", new Color(1f, 0.1f, 0.05f), 0f, new Color(2f, 0.1f, 0.05f));

        // Material de las señales: usa el Shader Graph de Assets/Shaders/SenalSalida.shadergraph
        string ruta = CARPETA + "/Mat_SenalSalida.mat";
        Material senal = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        Shader sg = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/SenalSalida.shadergraph");
        if (senal == null) { senal = new Material(sg); AssetDatabase.CreateAsset(senal, ruta); }
        senal.shader = sg;
        senal.SetColor("_ColorSenal", new Color(0.1f, 1.4f, 0.3f));
        senal.SetFloat("_Velocidad", 0f);
        senal.SetFloat("_Minimo", 1f);
        mats["Senal"] = senal;
    }

    static Material MaterialRopa(Color c, int i)
    {
        return Lit("Ropa_" + i, c);
    }

    static Material Lit(string nombre, Color color, float metalico = 0f, Color? emision = null)
    {
        if (mats.TryGetValue(nombre, out Material ya)) return ya;
        string ruta = CARPETA + "/Mat_" + nombre + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metalico);
        m.SetFloat("_Smoothness", 0.25f);
        if (emision.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emision.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m);
        mats[nombre] = m;
        return m;
    }

    static Transform Grupo(string nombre, Transform padre)
    {
        Transform t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        return t;
    }

    static Transform Punto(string nombre, Transform padre, Vector3 pos)
    {
        Transform t = Grupo(nombre, padre);
        t.position = pos;
        return t;
    }

    static GameObject Caja(string nombre, Transform padre, Vector3 centro, Vector3 tam, Material m, bool collider = true)
    {
        return Primitiva(PrimitiveType.Cube, nombre, padre, centro, tam, m, collider);
    }

    static GameObject Primitiva(PrimitiveType tipo, string nombre, Transform padre, Vector3 centro, Vector3 tam, Material m, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.position = centro;
        go.transform.localScale = tam;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void Losa(Transform p, string nombre, float x0, float x1, float z0, float z1, float yTope, Material m)
    {
        Caja(nombre, p, new Vector3((x0 + x1) / 2f, yTope - LOSA / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, LOSA, z1 - z0), m);
    }

    // Muro a lo largo de X (z constante). Huecos: (centro x, ancho, alto del hueco).
    static void MuroX(Transform p, string nombre, float z, float x0, float x1, float y, float alto, Material m, params Vector3[] huecos)
    {
        Muro(p, nombre, x0, x1, y, alto, m, huecos, (a, b, ya, yb) =>
            Caja(nombre, p, new Vector3((a + b) / 2f, (ya + yb) / 2f, z), new Vector3(b - a, yb - ya, MURO), m));
    }

    // Muro a lo largo de Z (x constante).
    static void MuroZ(Transform p, string nombre, float x, float z0, float z1, float y, float alto, Material m, params Vector3[] huecos)
    {
        Muro(p, nombre, z0, z1, y, alto, m, huecos, (a, b, ya, yb) =>
            Caja(nombre, p, new Vector3(x, (ya + yb) / 2f, (a + b) / 2f), new Vector3(MURO, yb - ya, b - a), m));
    }

    static void Muro(Transform p, string nombre, float a0, float a1, float y, float alto, Material m, Vector3[] huecos,
                     System.Action<float, float, float, float> segmento)
    {
        List<Vector3> hs = new List<Vector3>(huecos ?? new Vector3[0]);
        hs.Sort((u, v) => u.x.CompareTo(v.x));
        float cursor = a0;
        foreach (Vector3 h in hs)
        {
            float ha = h.x - h.y / 2f, hb = h.x + h.y / 2f;
            if (ha > cursor) segmento(cursor, ha, y, y + alto);
            if (h.z < alto) segmento(ha, hb, y + h.z, y + alto);   // dintel
            cursor = hb;
        }
        if (cursor < a1) segmento(cursor, a1, y, y + alto);
    }

    static TextMeshPro Texto(Transform p, string contenido, Vector3 posLocal, float tam, Color color, float ancho)
    {
        GameObject go = new GameObject("Texto");
        go.transform.SetParent(p, false);
        go.transform.localPosition = posLocal;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        if (fuente != null) t.font = fuente;
        t.text = contenido;
        t.fontSize = tam;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(ancho, 1f);
        return t;
    }

    // Texto pegado a un muro, legible desde la dirección "haciaLector".
    static void Rotulo(Transform p, string contenido, Vector3 pos, Vector3 haciaLector, float altoLetra, Color color, float ancho = 8f)
    {
        GameObject go = new GameObject("Rotulo_" + contenido.Split('\n')[0]);
        go.transform.SetParent(p);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(-haciaLector);
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        if (fuente != null) t.font = fuente;
        t.text = contenido;
        t.fontSize = altoLetra * 10f;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = new Vector2(ancho, altoLetra * 3f);
    }

    static void Set(Object o, string campo, Object valor)
    {
        SerializedObject so = new SerializedObject(o);
        so.FindProperty(campo).objectReferenceValue = valor;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Asignar<T>(SerializedProperty arr, T[] valores) where T : Object
    {
        arr.arraySize = valores.Length;
        for (int i = 0; i < valores.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = valores[i];
    }
}
#endif
