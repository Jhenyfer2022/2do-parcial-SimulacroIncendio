using UnityEngine;
using UnityEngine.AI;

// Ruta bloqueada: durante la emergencia un derrumbe con fuego tapa el pasillo de la salida principal.
// El NavMeshObstacle con "carve" recorta el NavMesh y las personas recalculan su ruta
// hacia la salida de emergencia.
public class BloqueoRuta : MonoBehaviour
{
    [SerializeField] NavMeshObstacle obstaculo;
    [SerializeField] GameObject derrumbe;
    [SerializeField] Fuego fuegoDerrumbe;
    [SerializeField] SenalSalida[] senalesBloqueadas;
    [SerializeField] Transform salidaBloqueada;
    [SerializeField] Transform salidaAlternativa;

    bool bloqueado;

    void Start()
    {
        if (!bloqueado)
        {
            if (obstaculo != null) obstaculo.enabled = false;
            if (derrumbe != null) derrumbe.SetActive(false);
        }
    }

    public void Programar(float segundos)
    {
        Invoke(nameof(Bloquear), segundos);
    }

    public void Bloquear()
    {
        if (bloqueado) return;
        bloqueado = true;
        if (derrumbe != null) derrumbe.SetActive(true);
        if (obstaculo != null)
        {
            obstaculo.carving = true;
            obstaculo.carveOnlyStationary = false;
            obstaculo.enabled = true;
        }
        if (fuegoDerrumbe != null)
        {
            fuegoDerrumbe.gameObject.SetActive(true);
            fuegoDerrumbe.Encender();
        }
        if (senalesBloqueadas != null)
            foreach (SenalSalida s in senalesBloqueadas) if (s != null) s.Bloquear();

        foreach (PersonaEvacuando p in FindObjectsByType<PersonaEvacuando>())
        {
            p.ReemplazarSalida(salidaBloqueada, salidaAlternativa);
        }
        HUDSimulacro.Aviso("¡DERRUMBE! La salida principal quedó bloqueada. Usa la SALIDA DE EMERGENCIA.", 6f);
    }
}
