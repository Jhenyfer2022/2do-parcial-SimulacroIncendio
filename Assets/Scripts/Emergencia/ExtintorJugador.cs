using UnityEngine;
using UnityEngine.InputSystem;

// Extintor: se recoge con E y se usa manteniendo el clic izquierdo.
// Lanza un raycast (con algo de grosor) y partículas de espuma. Solo apaga fuegos pequeños.
public class ExtintorJugador : MonoBehaviour
{
    [SerializeField] ParticleSystem espuma;
    [SerializeField] float alcance = 5f;
    [SerializeField] float radioChorro = 0.35f;
    [SerializeField] float cantidadPorSegundo = 12f;
    [SerializeField] float cargaSegundos = 25f;
    [SerializeField] Camera camara;

    bool recogido;
    float carga;
    float siguienteAviso;

    public bool Recogido => recogido;
    // Permite usar el extintor sin ratón (piloto automático que graba los videos de demostración).
    public bool UsoAutomatico { get; set; }
    public string TextoInteraccion => recogido ? "Extintor recogido" : "Recoger extintor (E)";

    void Awake()
    {
        carga = cargaSegundos;
    }

    public void Recoger(GameObject jugador)
    {
        if (recogido) return;
        recogido = true;
        if (camara == null) camara = jugador.GetComponentInChildren<Camera>();
        // Va pegado a la cámara para que se vea en la mano.
        transform.SetParent(camara.transform);
        transform.localPosition = new Vector3(0.35f, -0.35f, 0.6f);
        transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (GestorEmergencia.Instancia != null) GestorEmergencia.Instancia.ExtintorRecogido();
        HUDSimulacro.Aviso("Extintor recogido: mantén el clic izquierdo apuntando a un fuego pequeño. Q para soltarlo.", 4f);
    }

    // Tecla Q: deja el extintor en el suelo, delante del jugador. Se puede volver a recoger con E.
    public void Soltar()
    {
        if (!recogido) return;
        recogido = false;
        if (espuma != null) espuma.Stop();

        Transform cam = camara.transform;
        Vector3 adelante = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 punto = cam.position + adelante * 0.8f;
        transform.SetParent(null);
        transform.rotation = Quaternion.identity;
        // Busca el suelo debajo de ese punto para que no quede flotando ni atraviese el piso.
        if (Physics.Raycast(punto, Vector3.down, out RaycastHit suelo, 3f, ~0, QueryTriggerInteraction.Ignore))
            transform.position = suelo.point + Vector3.up * 0.3f;
        else
            transform.position = punto;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = true;
        if (GestorEmergencia.Instancia != null) GestorEmergencia.Instancia.ExtintorSoltado();
        HUDSimulacro.Aviso("Soltaste el extintor. Puedes recogerlo de nuevo con E.", 2.5f);
    }

    void Update()
    {
        if (!recogido || Time.timeScale == 0f) return;
        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
        {
            Soltar();
            return;
        }
        bool usar = (UsoAutomatico || (Mouse.current != null && Mouse.current.leftButton.isPressed)) && carga > 0f;
        if (espuma != null)
        {
            if (usar && !espuma.isPlaying) espuma.Play();
            if (!usar && espuma.isPlaying) espuma.Stop();
        }
        if (!usar) return;

        carga -= Time.deltaTime;
        if (carga <= 0f) HUDSimulacro.Aviso("El extintor se vació.", 3f);

        Ray ray = new Ray(camara.transform.position, camara.transform.forward);
        if (Physics.SphereCast(ray, radioChorro, out RaycastHit golpe, alcance, ~0, QueryTriggerInteraction.Collide))
        {
            Fuego fuego = golpe.collider.GetComponentInParent<Fuego>();
            if (fuego == null || !fuego.Encendido) return;
            if (fuego.EsGrande)
            {
                if (Time.time > siguienteAviso)
                {
                    HUDSimulacro.Aviso("¡Este fuego es demasiado grande para el extintor! Evacúa.", 3f);
                    siguienteAviso = Time.time + 3f;
                }
            }
            else if (fuego.AplicarAgua(cantidadPorSegundo * Time.deltaTime))
            {
                HUDSimulacro.Aviso("¡Fuego apagado!", 2f);
            }
        }
    }
}
