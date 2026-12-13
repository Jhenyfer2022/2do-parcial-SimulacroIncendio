using UnityEditor;
using UnityEngine;

// Herramientas > FICCT > Grabar video (ganar / perder): entra en Play y agrega el PilotoVideo,
// que juega solo y guarda los cuadros en Temp/video_<modo>/. Al terminar sale de Play.
[InitializeOnLoad]
public static class GrabarVideo
{
    const string CLAVE = "FICCT_VideoModo";

    static GrabarVideo()
    {
        EditorApplication.playModeStateChanged += Cambio;
    }

    [MenuItem("Herramientas/FICCT/Grabar video - ganar")]
    public static void Ganar() { Iniciar("ganar"); }

    [MenuItem("Herramientas/FICCT/Grabar video - perder")]
    public static void Perder() { Iniciar("perder"); }

    static void Iniciar(string modo)
    {
        if (EditorApplication.isPlaying) return;
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath("Temp/video_" + modo + "_estado.txt"), "Lanzado\n");
        EditorPrefs.SetString(CLAVE, modo);
        EditorApplication.isPlaying = true;
    }

    static void Cambio(PlayModeStateChange e)
    {
        string modo = EditorPrefs.GetString(CLAVE, "");
        if (string.IsNullOrEmpty(modo)) return;
        if (e == PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground = true;
            PilotoVideo p = new GameObject("PilotoVideo").AddComponent<PilotoVideo>();
            p.modo = modo;
        }
        else if (e == PlayModeStateChange.ExitingPlayMode)
        {
            EditorPrefs.DeleteKey(CLAVE);
        }
    }
}
