using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    private float currentHealth;
    [SerializeField] private float coneAngle = 70f;
    private float threshold;

    [Header("Death")]
    [Tooltip("Off for the player, on for enemies that should disappear.")]
    [SerializeField] private bool destroyOnDeath = false;
    [SerializeField] private float destroyDelay = 3f;

    [Tooltip("Optional. Gets a \"Hit\" trigger on damage and a \"Dead\" trigger on death.")]
    [SerializeField] private Animator animator;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead { get; private set; }
    public bool IsBlocking => isBlocking;
    /// <summary>Full width of the front cone (degrees) in which hits are blocked.</summary>
    public float BlockConeAngle => coneAngle;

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
        threshold = Mathf.Cos(coneAngle * 0.5f * Mathf.Deg2Rad);
    }
    private bool isBlocking = false;
    public void TakeDamage(DamageInfo info)
    {
        // This guard is what makes OnDied fire only once per life: OnDeath sets IsDead,
        // so every later hit stops here until Revive() clears it again.
        if (IsDead) return;
        
        if (isBlocking)
        {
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
    public void Revive()
    {
        currentHealth = maxHealth;
        // A block held at the moment of death would otherwise still count after the respawn.
        isBlocking = false;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        IsDead = false;
    }
}
