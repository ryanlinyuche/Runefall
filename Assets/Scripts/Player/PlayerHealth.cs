using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Tooltip("Number of heart containers. (Renamed from maxHearts, so the scene's old value no longer applies.)")]
    [SerializeField] private int heartContainers = 10;
    [Tooltip("Seconds of invulnerability after being hit, so one touch doesn't drain every heart.")]
    [SerializeField] private float invulnerableTime = 1f;
    [Tooltip("On death: refill hearts and respawn. Turn off if a game-over screen handles it.")]
    [SerializeField] private bool respawnOnDeath = true;

    public int MaxHealth => heartContainers * 2;
    public int Health { get; private set; }
    public bool IsDead => Health <= 0;
    public bool IsFull => Health >= MaxHealth;

    public event System.Action<int, int> Changed;
    public event System.Action Died;
    public bool RespawnOnDeath { get => respawnOnDeath; set => respawnOnDeath = value; }
    public event System.Action Blocked;

    [Tooltip("At or below this many hearts the screen edges glow red with a heartbeat.")]
    [SerializeField] private float lowHeartWarning = 3f;

    private float invulnerableUntil;

    private void Notify()
    {
        Changed?.Invoke(Health, MaxHealth);
        int low = Mathf.RoundToInt(lowHeartWarning * 2f);
        DamageFlash.SetDanger(Health > 0 && Health <= low ? Mathf.Lerp(0.35f, 1f, (low - Health) / Mathf.Max(1f, low - 1f)) : 0f);
    }

    private void Awake()
    {
        Health = MaxHealth;
    }

    private void Start()
    {
        Notify();
    }

    public bool TakeDamage(int hearts = 1) => TakeHalfHearts(hearts * 2);

    public bool TakeDamage(int hearts, Vector3 source) => TakeHalfHearts(hearts * 2, source);

    public bool TakeHalfHearts(int halves)
    {
        if (halves <= 0 || IsDead || Time.time < invulnerableUntil) return false;
        return ApplyDamage(halves);
    }

    public bool TakeHalfHearts(int halves, Vector3 source)
    {
        if (halves <= 0 || IsDead || Time.time < invulnerableUntil) return false;
        PlayerShield shield = GetComponent<PlayerShield>();
        if (shield != null && shield.TryBlock(source))
        {
            invulnerableUntil = Time.time + shield.GraceTime;
            Blocked?.Invoke();
            return false;
        }
        PlayerSword sword = PlayerSword.Active;
        if (sword != null && sword.TryBlock(source))
        {
            invulnerableUntil = Time.time + sword.GuardGrace;
            Blocked?.Invoke();
            return false;
        }
        return ApplyDamage(halves);
    }

    private bool ApplyDamage(int halves)
    {
        Health = Mathf.Max(0, Health - halves);
        DamageFlash.Show(Mathf.Clamp01(0.6f + 0.15f * (halves - 1)), Health <= 4);
        CameraShake.Add(0.35f + 0.15f * halves);
        Sfx.Play("player_hurt", 0.7f + 0.15f * halves);
        invulnerableUntil = Time.time + invulnerableTime;
        Notify();

        if (Health == 0)
        {
            Died?.Invoke();
            if (respawnOnDeath)
            {
                GetComponent<FirstPersonController>()?.Respawn();
                ResetHealth();
            }
        }
        return true;
    }

    public bool Heal(int hearts = 1)
    {
        if (hearts <= 0 || IsDead || IsFull) return false;
        Health = Mathf.Min(MaxHealth, Health + hearts * 2);
        Notify();
        return true;
    }

    public void ResetHealth()
    {
        Health = MaxHealth;
        invulnerableUntil = 0f;
        Notify();
    }

    public void SetMaxHealth(int containers, bool fill = true)
    {
        heartContainers = Mathf.Max(1, containers);
        Health = fill ? MaxHealth : Mathf.Min(Health, MaxHealth);
        Notify();
    }
}
