using UnityEngine;

/// <summary>
/// Pushes the player back when they take damage. Blocked hits fire no OnDamaged,
/// so they don't push. A hit can skip the push (DamageInfo.noKnockback) and/or bump the player
/// upward instead (DamageInfo.upwardBump, e.g. spikes).
/// </summary>
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerHitReaction : MonoBehaviour
{
    [Tooltip("Knockback speed on a hit (m/s). Keep it below the enemies' knockback.")]
    [SerializeField] private float knockbackStrength = 4f;

    private Health health;
    private PlayerMovement movement;

    private void Awake()
    {
        health = GetComponent<Health>();
        movement = GetComponent<PlayerMovement>();
    }

    private void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
    }

    private void HandleDamaged(DamageInfo info)
    {
        if (info.upwardBump > 0f)
        {
            movement.Bump(info.upwardBump);
        }
        if (info.noKnockback)
        {
            return;
        }
        Vector3 away = transform.position - info.sourcePosition;
        away.y = 0f;
        if (away == Vector3.zero)
        {
            away = -transform.forward;
        }
        movement.AddKnockback(away.normalized * knockbackStrength);
    }
}
