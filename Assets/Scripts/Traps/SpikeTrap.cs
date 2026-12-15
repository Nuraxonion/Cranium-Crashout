using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spike trap: the spikes pop out fast, stay up for a moment, then sink back slowly.
/// All timings are set in the Inspector.
///
/// Hurts the player's body only: the head (attached or thrown) is never hit.
/// With "Hurts Enemies" on, enemies standing on it take damage too.
/// Each living thing is hit at most once per pop.
/// A hit doesn't push: the player gets a small upward bump instead, enemies stay where they are.
/// Damage goes through Health.TakeDamage, so it counts toward the head knock-off like any hit.
///
/// Runs on its own (Auto Cycle) or is driven by a <see cref="SpikeTrapGroup"/>.
/// </summary>
public class SpikeTrap : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The spikes that move up and down. Their position in the prefab is the 'up' position.")]
    public Transform spikes;

    [Tooltip("The ground plate. Its collider sets the area the spikes cover.")]
    public Collider ground;

    [Header("Timing (s)")]
    [Tooltip("How long the spikes take to pop out. Short = fast.")]
    [Min(0.01f)] public float popUpTime = 0.08f;

    [Tooltip("How long the spikes stay fully out.")]
    [Min(0f)] public float stayUpTime = 0.5f;

    [Tooltip("How long the spikes take to sink back. Long = slow.")]
    [Min(0.01f)] public float retractTime = 1.2f;

    [Tooltip("Auto Cycle only: pause with the spikes down before the next pop.")]
    [Min(0f)] public float downTime = 1.5f;

    [Tooltip("Auto Cycle only: wait before the first pop. Use it to offset traps with the same timings.")]
    [Min(0f)] public float startDelay = 0f;

    [Tooltip("Pop on its own, in a loop. Turned off automatically when a SpikeTrapGroup controls this trap.")]
    public bool autoCycle = true;

    [Header("Damage")]
    [Min(0f)] public float damage = 20f;

    [Tooltip("Upward bump (m/s) for the player on a hit, instead of a push. 0 = none.")]
    [Min(0f)] public float bumpSpeed = 3f;

    [Tooltip("Layers checked for things to hurt (the player is on Default, enemies on Enemy).")]
    public LayerMask hitLayers = (1 << 0) | (1 << 6);

    [Tooltip("Also hurt enemies that stand on the trap.")]
    public bool hurtsEnemies = false;

    [Tooltip("The spikes hurt once they are at least this far out (0 = down, 1 = fully out).")]
    [Range(0.05f, 1f)] public float hurtFromHeight = 0.5f;

    [Tooltip("Height of the hurt zone above the ground plate (m).")]
    [Min(0.1f)] public float hurtZoneHeight = 1f;

    [Tooltip("How far the spikes sink when down, in the spikes' parent space. 0 = use the height of the spikes mesh.")]
    [Min(0f)] public float retractDistance = 0f;

    /// <summary>True from the start of a pop until the spikes are fully down again.</summary>
    public bool IsBusy { get; private set; }

    private Vector3 upPosition;
    private Vector3 downPosition;
    private float raised; // 0 = down, 1 = fully out
    private bool retracting;
    private readonly HashSet<Health> hitThisPop = new HashSet<Health>();
    private readonly Collider[] overlapBuffer = new Collider[32]; // reused every check: no garbage
    private Coroutine autoLoop;

    private void Awake()
    {
        if (spikes == null)
        {
            Transform found = transform.Find("SpikeGround/Spikes");
            spikes = found != null ? found : transform.Find("Spikes");
        }
        if (ground == null)
        {
            ground = GetComponentInChildren<Collider>();
        }
        if (spikes == null || ground == null)
        {
            Debug.LogError(name + ": SpikeTrap needs Spikes and Ground assigned.", this);
            enabled = false;
            return;
        }

        upPosition = spikes.localPosition;
        downPosition = upPosition - Vector3.up * GetRetractDistance();
        initialized = true;
        SetRaised(0f);
    }

    private void Start()
    {
        started = true;
        StartAutoLoop();
    }

    private bool started;
    private bool initialized; // Awake found the parts (else the trap switched itself off)

    // Re-enabled after being switched off: carry on with the own loop (Start only runs once).
    private void OnEnable()
    {
        if (started)
        {
            StartAutoLoop();
        }
    }

    // Disabling stops every coroutine: reset, so a SpikeTrapGroup never waits for a pop that will never end.
    private void OnDisable()
    {
        StopAllCoroutines();
        autoLoop = null;
        IsBusy = false;
        retracting = false;
        if (initialized)
        {
            SetRaised(0f);
        }
    }

    private void StartAutoLoop()
    {
        if (autoCycle && autoLoop == null)
        {
            autoLoop = StartCoroutine(AutoLoop());
        }
    }

    /// <summary>
    /// Runs one pop (out, stay, back down), after <paramref name="delay"/> seconds. Does nothing if a pop
    /// is already running or waiting. The trap counts as busy from this call on.
    /// </summary>
    public void Trigger(float delay = 0f)
    {
        if (!IsBusy && isActiveAndEnabled)
        {
            IsBusy = true;
            StartCoroutine(DelayedPop(delay));
        }
    }

    private IEnumerator DelayedPop(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }
        yield return Pop();
    }

    private IEnumerator AutoLoop()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }
        while (autoCycle)
        {
            yield return Pop();
            yield return new WaitForSeconds(downTime);
        }
        autoLoop = null;
    }

    private IEnumerator Pop()
    {
        IsBusy = true;
        retracting = false;
        hitThisPop.Clear();
        // One sound per row: the library's Min Interval drops the other traps popping in the same moment.
        GameSfx.Play(SfxId.Spikes, transform.position);

        yield return MoveSpikes(0f, 1f, popUpTime);

        if (stayUpTime > 0f)
        {
            yield return new WaitForSeconds(stayUpTime);
        }

        retracting = true;
        yield return MoveSpikes(1f, 0f, retractTime);

        retracting = false;
        IsBusy = false;
    }

    private IEnumerator MoveSpikes(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetRaised(Mathf.Lerp(from, to, t / duration));
            yield return null;
        }
        SetRaised(to);
    }

    private void SetRaised(float amount)
    {
        raised = amount;
        spikes.localPosition = Vector3.Lerp(downPosition, upPosition, raised);
    }

    private void FixedUpdate()
    {
        // Hurts while the spikes come out and while they stay up. Sinking spikes are harmless.
        if (IsBusy && !retracting && raised >= hurtFromHeight)
        {
            HurtWhatIsOnTop();
        }
    }

    private void HurtWhatIsOnTop()
    {
        GetHurtZone(out Vector3 center, out Vector3 halfSize);
        int count = Physics.OverlapBoxNonAlloc(center, halfSize, overlapBuffer, transform.rotation, hitLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider hit = overlapBuffer[i];
            // Body only: the head is never hurt by spikes, attached or thrown.
            if (hit.GetComponentInParent<HeadController>() != null)
            {
                continue;
            }

            Health health = hit.GetComponentInParent<Health>();
            if (health == null || health.IsDead || hitThisPop.Contains(health))
            {
                continue;
            }

            bool isPlayer = health.CompareTag("Player");
            bool isEnemy = health.GetComponent<EnemyBase>() != null;
            if (!isPlayer && !(isEnemy && hurtsEnemies))
            {
                continue;
            }

            hitThisPop.Add(health);

            // The source is straight below the target, so there is no direction to block from.
            // No push (noKnockback); the player gets a small upward bump instead.
            Vector3 below = health.transform.position;
            below.y = center.y - halfSize.y;

            health.TakeDamage(new DamageInfo
            {
                amount = damage,
                sourcePosition = below,
                attacker = gameObject,
                unblockable = true,
                noKnockback = true,
                upwardBump = isPlayer ? bumpSpeed : 0f,
            });
        }
    }

    private void GetHurtZone(out Vector3 center, out Vector3 halfSize)
    {
        Bounds b = ground.bounds;
        // A little smaller than the plate, so standing on the very edge of the next tile doesn't count.
        halfSize = new Vector3(b.extents.x * 0.9f, hurtZoneHeight * 0.5f, b.extents.z * 0.9f);
        center = new Vector3(b.center.x, b.max.y + halfSize.y, b.center.z);
    }

    private float GetRetractDistance()
    {
        if (retractDistance > 0f)
        {
            return retractDistance;
        }

        // Use the height of the spikes mesh, converted into the spikes' parent space.
        MeshFilter mesh = spikes.GetComponentInChildren<MeshFilter>();
        if (mesh == null || mesh.sharedMesh == null)
        {
            return 0.5f;
        }
        float worldHeight = mesh.sharedMesh.bounds.size.y * mesh.transform.lossyScale.y;
        float parentScale = spikes.parent != null ? spikes.parent.lossyScale.y : 1f;
        return worldHeight / Mathf.Max(0.0001f, parentScale) + 0.02f;
    }

    private void OnDrawGizmosSelected()
    {
        if (ground == null)
        {
            return;
        }
        GetHurtZone(out Vector3 center, out Vector3 halfSize);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
        Gizmos.matrix = Matrix4x4.TRS(center, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, halfSize * 2f);
    }
}
