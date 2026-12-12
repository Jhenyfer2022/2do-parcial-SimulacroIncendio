using UnityEngine;
using UnityEngine.UI;

public class ResultadoReinicio : MonoBehaviour
{
    [SerializeField] GestorEmergencia gestor;
    [SerializeField] Button boton;

    void Start()
    {
        if (boton != null) boton.onClick.AddListener(() => gestor.Reiniciar());
    }
}
