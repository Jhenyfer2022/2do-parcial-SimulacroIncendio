using UnityEngine;

// Hace que un letrero (por ejemplo "?" o "¡AYUDA!") siempre mire a la cámara.
public class MirarCamara : MonoBehaviour
{
    Camera camara;

    void LateUpdate()
    {
        if (camara == null) camara = Camera.main;
        if (camara == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - camara.transform.position);
    }
}
