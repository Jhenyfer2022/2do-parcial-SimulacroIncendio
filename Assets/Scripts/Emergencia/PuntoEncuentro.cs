using UnityEngine;

// Zona del patio: cuando el jugador entra, termina el simulacro y se muestran los resultados.
public class PuntoEncuentro : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;

    void OnTriggerEnter(Collider otro)
    {
        if (gestor != null && otro.GetComponentInParent<ControladorPrimeraPersona>() != null)
        {
            gestor.LlegadaAlEncuentro();
        }
    }
}
