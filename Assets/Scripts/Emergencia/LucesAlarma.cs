using UnityEngine;

// Iluminación del edificio. Al empezar la emergencia se cortan las luces normales
// (y sus lámparas dejan de brillar) y quedan solo las luces de emergencia.
public class LucesAlarma : MonoBehaviour
{
    [Header("Luces de emergencia")]
    [SerializeField] Light[] luces;              // rojas, parpadean
    [SerializeField] Light[] lucesFijas;         // verdes junto a las salidas
    [SerializeField] float intensidadMaxima = 4f;
    [SerializeField] float velocidad = 2f;

    [Header("Luces normales")]
    [SerializeField] Light[] lucesNormales;
    [SerializeField] Renderer[] lamparas;
    [SerializeField] Material lamparaApagada;

    [Header("Ambiente")]
    [SerializeField] Light sol;
    [SerializeField] float intendidadSolEmergencia = 0.25f;
    [SerializeField] float intensidadCieloEmergencia = 0.15f;

    bool activas;

    void Awake()
    {
        foreach (Light luz in luces) if (luz != null) luz.enabled = false;
        if (lucesFijas != null) foreach (Light luz in lucesFijas) if (luz != null) luz.enabled = false;
    }

    public void Activar()
    {
        if (activas) return;
        activas = true;

        if (lucesNormales != null) foreach (Light luz in lucesNormales) if (luz != null) luz.enabled = false;
        if (lamparas != null && lamparaApagada != null)
            foreach (Renderer r in lamparas) if (r != null) r.sharedMaterial = lamparaApagada;

        if (sol != null) sol.intensity = intendidadSolEmergencia;
        RenderSettings.ambientIntensity = intensidadCieloEmergencia;
        DynamicGI.UpdateEnvironment();

        foreach (Light luz in luces) if (luz != null) luz.enabled = true;
        if (lucesFijas != null) foreach (Light luz in lucesFijas) if (luz != null) luz.enabled = true;
    }

    void Update()
    {
        if (!activas) return;
        float latido = Mathf.PingPong(Time.time * velocidad, 1f);
        foreach (Light luz in luces)
        {
            if (luz != null) luz.intensity = (0.15f + 0.85f * latido) * intensidadMaxima;
        }
    }
}
