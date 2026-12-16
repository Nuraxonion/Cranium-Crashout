using System;
using UnityEngine;
using UnityEngine.Serialization;


public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;

    // Was "coneAngle": FormerlySerializedAs keeps the values already saved in scenes and prefabs (e.g. Level2's player: 50).
    [Tooltip("Full width (degrees) of the cone in front of this character in which hits are blocked while blocking. Read on every hit, so it can be tuned in Play mode.")]
    [FormerlySerializedAs("coneAngle")]
    [SerializeField, Range(0f, 360f)] private float blockAngle = 70f;

    [Header("Death")]
    [Tooltip("Off for the player, on for enemies that should disappear.")]
    [SerializeField] private bool destroyOnDeath = false;
    [SerializeField] private float destroyDelay = 3f;

    [Tooltip("Optional. Gets a \"Hit\" trigger on damage and a \"Dead\" trigger on death.")]
    [SerializeField] private Animator animator;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead { get; private set; }

    // Time.time until which no damage is taken (set by Revive). It's a point in time,
    // not a countdown, so it runs out on its own and can't get stuck on.
    private float invulnerableUntil = float.NegativeInfinity;
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    public bool IsBlocking => isBlocking;
    /// <summary>Full width of the front cone (degrees) in which hits are blocked.</summary>
    public float BlockConeAngle => blockAngle;

    /// <summary>Raised when a hit is blocked.</summary>
    public event Action<DamageInfo> OnBlocked;

    /// <summary>Raised when HP is actually lost (not on a blocked hit).</summary>
    public event Action<DamageInfo> OnDamaged;

    /// <summary>Raised once, when HP reaches 0.</summary>
    public event Action OnDied;

    /// <summary>Raised whenever HP changes: (current, max). Fired by damage now; healing should fire it too.</summary>
    public event Action<float, float> OnHealthChanged;

    void Awake()
    {
        currentHealth = maxHealth;
    }
    private bool isBlocking = false;
    public void TakeDamage(DamageInfo info)
    {
        // This guard is what makes OnDied fire only once per life: OnDeath sets IsDead,
        // so every later hit stops here until Revive() clears it again.
        if (IsDead) return;

        // Every damage source (enemy swords, DamageBox, player attacks) goes through here,
        // so this one check covers them all.
        if (IsInvulnerable) return;

        // Unblockable hits (e.g. spike traps) always go through, whatever the facing.
        if (isBlocking && !info.unblockable)
        {
            // Computed per hit, so a Block Angle changed in Play mode applies at once.
            float threshold = Mathf.Cos(blockAngle * 0.5f * Mathf.Deg2Rad);
            if (IsInFrontCone(info.sourcePosition, threshold))
            {
                Debug.unityLogger.Log("Damage Blocked");
                OnBlocked?.Invoke(info);
            }
            else CalculateDamageTaken(info);
        }
        else
        {
            CalculateDamageTaken(info);


        }
        if (currentHealth <= 0) OnDeath();
    }

    void OnDeath()
    {
        IsDead = true;

        // A death always ends invulnerability, so it can never carry over into the next life.
        invulnerableUntil = float.NegativeInfinity;

        if (CompareTag("Player"))
        {
            Debug.unityLogger.Log("Player is dead");
            OnDied?.Invoke();
            return;
        }
        else Debug.Log(gameObject.name + " died");

        if (animator != null) animator.SetTrigger("Dead");
        OnDied?.Invoke();

        if (destroyOnDeath) Destroy(gameObject, destroyDelay);
    }

    public void Blocking()
    {
        isBlocking = true;
    }
    public void NotBlocking()
    {
        isBlocking = false;
    }
    bool IsInFrontCone(Vector3 attackerPos, float threshold)
    {
        Vector3 toAttacker = attackerPos - transform.position;
        toAttacker.y = 0f;
        toAttacker.Normalize();

        float dot = Vector3.Dot(transform.forward, toAttacker);


        return dot >= threshold;
    }

    void CalculateDamageTaken(DamageInfo info)
    {
        currentHealth = Mathf.Max(0f, currentHealth - info.amount);
        Debug.Log($"{gameObject.name} Took {info.amount} damage. Hp: {currentHealth}");
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (animator != null) animator.SetTrigger("Hit");
        OnDamaged?.Invoke(info);
    }
    /// <summary>
    /// Full HP again. For <paramref name="invulnerableSeconds"/> afterwards no damage is taken,
    /// so enemies waiting near the respawn point can't kill the player straight away.
    /// </summary>
    public void Revive(float invulnerableSeconds = 0f)
    {
        // Assigned, not added: reviving again replaces the old window instead of stacking it.
        invulnerableUntil = Time.time + Mathf.Max(0f, invulnerableSeconds);

        currentHealth = maxHealth;
        // A block held at the moment of death would otherwise still count after the respawn.
        isBlocking = false;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        IsDead = false;
    }
    /// <summary>Heals up to max health. Does nothing while dead or at full health.</summary>
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f || currentHealth >= maxHealth) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}
