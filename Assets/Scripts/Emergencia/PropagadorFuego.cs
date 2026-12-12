using System.Collections;
using UnityEngine;

// Propagación: con una corrutina enciende un fuego nuevo en otra zona cada cierto tiempo.
public class PropagadorFuego : MonoBehaviour
{
    [SerializeField] Fuego[] fuegos;
    [SerializeField] float[] segundosEntreFuegos = { 0f, 30f, 30f, 40f, 40f };
    [SerializeField] float intervaloPorDefecto = 36f;

    bool iniciado;

    void Awake()
    {
        foreach (Fuego f in fuegos)
        {
            if (f != null) f.gameObject.SetActive(false);
        }
    }

    public void Iniciar()
    {
        if (iniciado) return;
        iniciado = true;
        StartCoroutine(Propagar());
    }

    IEnumerator Propagar()
    {
        for (int i = 0; i < fuegos.Length; i++)
        {
            float espera = i < segundosEntreFuegos.Length ? segundosEntreFuegos[i] : intervaloPorDefecto;
            yield return new WaitForSeconds(espera);
            if (fuegos[i] == null) continue;
            fuegos[i].gameObject.SetActive(true);
            fuegos[i].Encender();
            if (i > 0) HUDSimulacro.Aviso("El fuego se está propagando a otra zona del edificio.", 3f);
        }
    }
}
