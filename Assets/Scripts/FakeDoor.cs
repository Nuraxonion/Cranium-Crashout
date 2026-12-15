using System.Collections;
using UnityEngine;

/// <summary>
/// A trap that looks exactly like a <see cref="Door"/> but never opens: pressing Interact (E / gamepad B)
/// in its trigger zone rattles the door and damages the player instead.
///
/// Used on FakeDoor.prefab, a Prefab Variant of Door.prefab with Door swapped for this component, so the
/// model, colliders and NavMeshObstacle stay identical to the real door.
///
/// - Damage goes through Health.TakeDamage like any hit: blocking (facing the door) stops it, the
///   player's hit reaction pushes them away from the door, and it counts toward the head knock-off.
/// - At most one bite per Cooldown. Nothing happens while paused, while the player is dead, or outside the zone.
/// </summary>
public class FakeDoor : MonoBehaviour
{
    const string PlayerTag = "Player";

    [Tooltip("Parent of the door leaf; it rattles around its own Y axis. Optional: without it the door just doesn't shake.")]
    [SerializeField] private Transform hinge;

    [Header("Damage")]
    [Tooltip("Damage per bite (the player has 100 HP; a Swordsman hit is 25).")]
    [SerializeField, Min(0f)] private float damage = 15f;

    [Tooltip("Seconds after a bite before the next Interact can bite again.")]
    [SerializeField, Min(0f)] private float cooldown = 1.2f;

    [Header("Shake")]
    [Tooltip("How far the door rattles each way (degrees).")]
    [SerializeField, Min(0f)] private float shakeAngle = 4f;

    [Tooltip("How long the rattle lasts (s).")]
    [SerializeField, Min(0.01f)] private float shakeDuration = 0.35f;

    [Tooltip("Rattles per second.")]
    [SerializeField, Min(0.1f)] private float shakeFrequency = 18f;

    private Quaternion closedRotation;
    private Transform player;
    private Health playerHealth;
    private float nextBiteTime = float.NegativeInfinity;
    private Coroutine shake;

    private void Awake()
    {
        if (hinge == null)
        {
            Debug.LogWarning($"FakeDoor '{name}': no Hinge assigned, so it won't shake (it still bites).", this);
        }
        else
        {
            closedRotation = hinge.localRotation;
        }
    }

    private void Update()
    {
        if (player == null || PauseController.IsPausedNow || Time.time < nextBiteTime)
        {
            return;
        }
        if (playerHealth == null || playerHealth.IsDead)
        {
            return;
        }
        if (GameInput.Interact != null && GameInput.Interact.WasPressedThisFrame())
        {
            Bite();
        }
    }

    private void Bite()
    {
        nextBiteTime = Time.time + cooldown;
        GameSfx.Play(SfxId.Door, DoorCenter());

        if (hinge != null)
        {
            if (shake != null)
            {
                StopCoroutine(shake);
            }
            shake = StartCoroutine(Shake());
        }

        playerHealth.TakeDamage(new DamageInfo
        {
            amount = damage,
            sourcePosition = DoorCenter(),
            attacker = gameObject,
            unblockable = false,
        });
        Debug.Log($"FakeDoor '{name}': bit the player for {damage}.", this);
    }

    // The door leaf's middle (for the knockback direction and blocking), else this object.
    private Vector3 DoorCenter()
    {
        if (hinge != null)
        {
            foreach (Collider leafCollider in hinge.GetComponentsInChildren<Collider>())
            {
                if (!leafCollider.isTrigger && leafCollider.enabled)
                {
                    return leafCollider.bounds.center;
                }
            }
        }
        return transform.position;
    }

    // A quick rattle around the hinge that fades out and ends exactly in the closed pose.
    private IEnumerator Shake()
    {
        for (float t = 0f; t < shakeDuration; t += Time.deltaTime)
        {
            float fade = 1f - t / shakeDuration;
            float angle = Mathf.Sin(t * shakeFrequency * 2f * Mathf.PI) * shakeAngle * fade;
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, angle, 0f);
            yield return null;
        }
        hinge.localRotation = closedRotation;
        shake = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(PlayerTag))
        {
            player = other.transform;
            playerHealth = other.GetComponentInParent<Health>();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(PlayerTag) && other.transform == player)
        {
            player = null;
            playerHealth = null;
        }
    }
}
