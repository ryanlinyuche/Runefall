using UnityEngine;

public class PlayerFootsteps : MonoBehaviour
{
    [SerializeField] private float strideLength = 2.3f;
    [SerializeField] private float minSpeed = 1.2f;

    private CharacterController controller;
    private float travelled;
    private bool wasGrounded = true;
    private float fallSpeed, airTime;

    private void Awake() => controller = GetComponent<CharacterController>();

    private void Update()
    {
        if (controller == null || !controller.enabled) return;
        Vector3 v = controller.velocity;
        bool grounded = controller.isGrounded;

        if (!grounded)
        {
            airTime += Time.deltaTime;
            fallSpeed = Mathf.Max(fallSpeed, -v.y);
            if (wasGrounded && v.y > 2f) Sfx.Play("jump", 0.8f);
        }
        else if (!wasGrounded)
        {
            if (airTime > 0.25f)
            {
                float hard = Mathf.InverseLerp(3f, 20f, fallSpeed);
                Sfx.Play("land", Mathf.Lerp(0.4f, 1f, hard), Mathf.Lerp(1.1f, 0.85f, hard));
                Step(0.9f);
            }
            travelled = 0f;
            fallSpeed = 0f;
            airTime = 0f;
        }
        wasGrounded = grounded;

        float speed = new Vector2(v.x, v.z).magnitude;
        if (!grounded || speed < minSpeed) { travelled = Mathf.Min(travelled, strideLength * 0.6f); return; }
        travelled += speed * Time.deltaTime;
        if (travelled >= strideLength)
        {
            travelled -= strideLength;
            Step(Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(minSpeed, 9f, speed)));
        }
    }

    private void Step(float volume)
    {
        bool grass = false;
        if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            string n = hit.collider.name.ToLowerInvariant();
            var r = hit.collider.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null) n += " " + r.sharedMaterial.name.ToLowerInvariant();
            grass = n.Contains("grass") || n.Contains("terrain") || hit.collider is TerrainCollider;
        }
        Sfx.Play(grass ? "step_grass" : "step_stone", volume, 1f, 0.1f);
    }
}
