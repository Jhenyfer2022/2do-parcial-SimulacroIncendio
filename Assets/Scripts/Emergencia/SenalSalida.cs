using TMPro;
using UnityEngine;

// Señal de salida con el material del Shader Graph "SenalSalida".
// El shader recibe color, velocidad y brillo mínimo: con eso parpadea o se queda fija según el estado.
public class SenalSalida : MonoBehaviour
{
    public enum EstadoSenal { Normal, Emergencia, Bloqueada }

    [SerializeField] Renderer modelo;
    [SerializeField] TMP_Text texto;
    [SerializeField] Color normal = new Color(0.1f, 1.4f, 0.3f);
    [SerializeField] Color emergencia = new Color(0.2f, 3.5f, 0.6f);
    [SerializeField] Color bloqueada = new Color(3.5f, 0.15f, 0.05f);

    static readonly int idColor = Shader.PropertyToID("_ColorSenal");
    static readonly int idVelocidad = Shader.PropertyToID("_Velocidad");
    static readonly int idMinimo = Shader.PropertyToID("_Minimo");

    EstadoSenal estado;
    MaterialPropertyBlock bloque;
    string textoOriginal;

    public EstadoSenal Estado => estado;

    void Awake()
    {
        if (modelo == null) modelo = GetComponentInChildren<Renderer>();
        if (texto != null) textoOriginal = texto.text;
        EstablecerNormal();
    }

    public void EstablecerNormal() { Aplicar(EstadoSenal.Normal); }
    public void ActivarEmergencia() { if (estado != EstadoSenal.Bloqueada) Aplicar(EstadoSenal.Emergencia); }
    public void Bloquear() { Aplicar(EstadoSenal.Bloqueada); }

    void Aplicar(EstadoSenal nuevo)
    {
        estado = nuevo;
        if (modelo == null) return;
        if (bloque == null) bloque = new MaterialPropertyBlock();
        modelo.GetPropertyBlock(bloque);
        switch (estado)
        {
            case EstadoSenal.Normal:      // verde fija
                bloque.SetColor(idColor, normal);
                bloque.SetFloat(idVelocidad, 0f);
                bloque.SetFloat(idMinimo, 1f);
                break;
            case EstadoSenal.Emergencia:  // verde intensa que parpadea
                bloque.SetColor(idColor, emergencia);
                bloque.SetFloat(idVelocidad, 4f);
                bloque.SetFloat(idMinimo, 0.25f);
                break;
            case EstadoSenal.Bloqueada:   // roja con parpadeo rápido
                bloque.SetColor(idColor, bloqueada);
                bloque.SetFloat(idVelocidad, 10f);
                bloque.SetFloat(idMinimo, 0.05f);
                break;
        }
        modelo.SetPropertyBlock(bloque);
        if (texto != null) texto.text = estado == EstadoSenal.Bloqueada ? "SALIDA BLOQUEADA" : textoOriginal;
    }
}
