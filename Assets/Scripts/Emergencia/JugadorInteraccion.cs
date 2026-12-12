using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Raycast desde la cámara: muestra qué se puede hacer y ejecuta la acción con E.
public class JugadorInteraccion : MonoBehaviour
{
    [SerializeField] Camera camara;
    [SerializeField] float distancia = 3f;
    [SerializeField] Text textoAyuda;
    [SerializeField] LayerMask capas = ~0;

    void Update()
    {
        if (camara == null) return;
        bool pulsoE = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        Ray ray = new Ray(camara.transform.position, camara.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit golpe, distancia, capas, QueryTriggerInteraction.Ignore))
        {
            Mostrar("");
            return;
        }

        PersonaRescatable rescatable = golpe.collider.GetComponentInParent<PersonaRescatable>();
        PersonaEvacuando persona = golpe.collider.GetComponentInParent<PersonaEvacuando>();
        PulsadorAlarma pulsador = golpe.collider.GetComponentInParent<PulsadorAlarma>();
        PuertaHumo puerta = golpe.collider.GetComponentInParent<PuertaHumo>();
        ExtintorJugador extintor = golpe.collider.GetComponentInParent<ExtintorJugador>();

        if (rescatable != null)
        {
            Mostrar(rescatable.TextoInteraccion);
            if (pulsoE) rescatable.Interactuar(transform);
        }
        else if (persona != null && persona.PuedeGuiarse)
        {
            Mostrar(persona.TextoInteraccion);
            if (pulsoE) persona.Guiar(transform);
        }
        else if (pulsador != null)
        {
            Mostrar(pulsador.TextoInteraccion);
            if (pulsoE) pulsador.Activar();
        }
        else if (puerta != null)
        {
            Mostrar(puerta.TextoInteraccion);
            if (pulsoE) puerta.Cerrar();
        }
        else if (extintor != null && !extintor.Recogido)
        {
            Mostrar(extintor.TextoInteraccion);
            if (pulsoE) extintor.Recoger(gameObject);
        }
        else
        {
            Mostrar("");
        }
    }

    void Mostrar(string texto)
    {
        if (textoAyuda != null) textoAyuda.text = texto;
    }
}
