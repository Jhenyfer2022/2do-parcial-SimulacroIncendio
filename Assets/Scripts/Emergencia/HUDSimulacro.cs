using UnityEngine;
using UnityEngine.UI;

// HUD: estado del simulacro, lista de misiones y avisos temporales.
public class HUDSimulacro : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;
    [SerializeField] Text textoEstado;
    [SerializeField] Text textoAviso;

    static HUDSimulacro instancia;
    string aviso;
    float avisoHasta;

    void Awake()
    {
        instancia = this;
    }

    public static void Aviso(string mensaje, float segundos = 4f)
    {
        if (instancia == null) return;
        instancia.aviso = mensaje;
        instancia.avisoHasta = Time.unscaledTime + segundos;
    }

    void Update()
    {
        if (textoEstado != null && gestor != null)
        {
            textoEstado.text = gestor.Finalizado ? "" : gestor.ResumenHUD();
        }
        if (textoAviso != null)
        {
            textoAviso.text = Time.unscaledTime < avisoHasta && !(gestor != null && gestor.Finalizado) ? aviso : "";
        }
    }
}
