using UnityEngine;

// Humo del edificio: niebla que se vuelve más densa con el tiempo.
// Dentro del edificio hace daño (más de pie que agachado, ver SaludJugador).
// Cerrar la puerta antihumo frena su avance.
public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.32f, 0.31f, 0.3f);
    [SerializeField] float densidadMaxima = 0.07f;
    [SerializeField] float densidadExterior = 0.006f;
    [SerializeField] float segundosHastaMaximo = 150f;
    [SerializeField] float nivelContenido = 0.55f;     // con la puerta cerrada el humo no pasa de aquí
    [SerializeField] Bounds edificio = new Bounds(new Vector3(16.5f, 7f, 7.5f), new Vector3(33f, 14f, 15f));

    bool activo;
    bool contenido;
    float nivel;
    SaludJugador jugador;

    public float Nivel => nivel;

    public void Activar()
    {
        activo = true;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = 0f;
    }

    public void Contener()
    {
        contenido = true;
    }

    public void RegistrarJugador(SaludJugador salud)
    {
        jugador = salud;
    }

    void Update()
    {
        if (!activo) return;

        // Sin la puerta cerrada el humo llega al máximo; cerrada, se queda en un nivel más bajo.
        nivel = Mathf.MoveTowards(nivel, contenido ? nivelContenido : 1f, Time.deltaTime / segundosHastaMaximo);

        bool dentro = jugador != null && edificio.Contains(jugador.transform.position);
        float objetivo = dentro ? densidadMaxima * nivel : densidadExterior * nivel;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, objetivo, 0.05f * Time.deltaTime);

        if (jugador != null) jugador.Humo(dentro ? nivel : 0f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        Gizmos.DrawWireCube(edificio.center, edificio.size);
    }
}
