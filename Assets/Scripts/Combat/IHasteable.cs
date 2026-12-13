using UnityEngine;

public interface IHasteable
{
    void ApplyHaste(float multiplier);
}

public class HasteAura : MonoBehaviour
{
    private Color color;
    private Shader shader;
    private float next;
    private CharacterController cc;

    public void Setup(Color c, Shader s)
    {
        color = c;
        shader = s;
        cc = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.12f;
        Vector3 at = cc != null ? cc.bounds.center + Random.insideUnitSphere * cc.radius : transform.position + Vector3.up;
        MagicFx.Burst(at, color * 0.7f, 2, 1.2f, 0.18f, 0.5f, shader);
    }
}
