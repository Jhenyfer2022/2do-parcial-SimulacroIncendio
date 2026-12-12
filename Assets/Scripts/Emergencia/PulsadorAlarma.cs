using UnityEngine;

// Misión: activar el pulsador de alarma antes de que salte el detector automático.
public class PulsadorAlarma : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;
    [SerializeField] Renderer boton;
    [SerializeField] Material materialActivado;
    bool activado;

    public string TextoInteraccion =>
        activado ? "Alarma activada" :
        gestor != null && gestor.EmergenciaActiva ? "La alarma ya está sonando" : "Activar la alarma de incendio (E)";

    public void Activar()
    {
        if (activado || gestor == null) return;
        if (gestor.EmergenciaActiva) return;
        activado = true;
        if (boton != null && materialActivado != null) boton.sharedMaterial = materialActivado;
        gestor.CompletarMisionPulsador();
        gestor.IniciarEmergencia();
    }
}
