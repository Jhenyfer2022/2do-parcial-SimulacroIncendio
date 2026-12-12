using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Misión: cerrar la puerta antihumo del laboratorio para frenar el humo.
// Se acciona con E sobre la manija/pulsador; la hoja se desliza con una corrutina.
public class PuertaHumo : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;
    [SerializeField] Transform hoja;
    [SerializeField] float tiempoCierre = 0.8f;
    [SerializeField] Vector3 desplazamientoCierre = new Vector3(-1.7f, 0f, 0f);
    [SerializeField] NavMeshObstacle obstaculo;
    [SerializeField] HumoAmbiente humo;

    bool cerrada;

    public string TextoInteraccion => cerrada ? "Puerta antihumo cerrada" : "Cerrar la puerta antihumo (E)";

    void Awake()
    {
        if (hoja == null) hoja = transform;
        if (obstaculo != null) obstaculo.enabled = false;
    }

    public void Cerrar()
    {
        if (cerrada) return;
        cerrada = true;
        StopAllCoroutines();
        StartCoroutine(CerrarCoroutine());
        if (humo != null) humo.Contener();
        if (gestor != null) gestor.CompletarMisionPuerta();
    }

    IEnumerator CerrarCoroutine()
    {
        Vector3 inicio = hoja.position;
        Vector3 destino = inicio + desplazamientoCierre;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / tiempoCierre;
            hoja.position = Vector3.Lerp(inicio, destino, t);
            yield return null;
        }
        if (obstaculo != null)
        {
            obstaculo.carving = true;
            obstaculo.enabled = true;
        }
    }
}
