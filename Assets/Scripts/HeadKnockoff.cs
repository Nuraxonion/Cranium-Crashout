using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The values for <see cref="HeadKnockoff"/>. They live on PlayerItemsSetup (Systems prefab), so they
/// can be tuned in the Editor and are kept after Play mode; the player's HeadKnockoff reads them live.
/// </summary>
[Serializable]
public class HeadKnockoffSettings
{
    [Tooltip("The head is knocked off when the player takes at least this much damage within Window.")]
    [Min(0f)] public float threshold = 30f;

    [Tooltip("How far back damage is added up (s).")]
    [Min(0.01f)] public float window = 0.8f;

    [Tooltip("Impulse on the head, horizontally away from the hit that knocked it off.")]
    [Min(0f)] public float knockForce = 5f;

    [Tooltip("Extra upward impulse on the head.")]
    [Min(0f)] public float knockUpForce = 3f;

    [Tooltip("After the head is back on (picked up or respawn), damage doesn't count for this long (s).")]
    [Min(0f)] public float grace = 1.5f;
}

/// <summary>
/// Knocks the player's head off when they take a lot of damage in a short time: at least
/// Threshold within Window. Uses HeadController.Detach, so it counts as knocked off (no head damage).
///
/// Counts only damage that really takes HP (Health.OnDamaged): blocked hits, hits while
/// invulnerable or dead never get here. A killing blow never knocks the head off.
/// Added to the player root at runtime by PlayerItemsSetup, which also hands over the settings.
/// </summary>
[RequireComponent(typeof(Health))]
public class HeadKnockoff : MonoBehaviour
{
    private struct Hit
    {
        public float time;
        public float amount;
    }

    [Tooltip("Only used if this component is placed in a scene by hand; PlayerItemsSetup hands over its own values.")]
    [SerializeField] private HeadKnockoffSettings settings = new HeadKnockoffSettings();
    private readonly List<Hit> recentHits = new List<Hit>();

    private Health health;
    private HeadController head;
    private float graceUntil = float.NegativeInfinity;

    /// <summary>The values to use. The same object as on PlayerItemsSetup, so changes there apply at once.</summary>
    public HeadKnockoffSettings Settings
    {
        get => settings;
        set => settings = value ?? new HeadKnockoffSettings();
    }

    private void Awake()
    {
        health = GetComponent<Health>();
        HeadLauncher launcher = GetComponent<HeadLauncher>();
        head = launcher != null ? launcher.HeadController : null;
        if (head == null)
        {
            Debug.LogWarning("HeadKnockoff: no head found (HeadLauncher.HeadController), so the head can't be knocked off.", this);
        }
    }

    private void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
        health.OnDied += Clear;
        if (head != null)
        {
            head.OnReattached += HandleReattached;
        }
    }

    private void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        health.OnDied -= Clear;
        if (head != null)
        {
            head.OnReattached -= HandleReattached;
        }
    }

    private void HandleDamaged(DamageInfo info)
    {
        // OnDamaged comes before the death: a killing blow never knocks the head off.
        if (head == null || !head.IsAttached || health.CurrentHealth <= 0f || Time.time < graceUntil)
        {
            return;
        }

        float now = Time.time;
        recentHits.Add(new Hit { time = now, amount = info.amount });
        recentHits.RemoveAll(h => now - h.time > settings.window);

        float total = 0f;
        foreach (Hit h in recentHits)
        {
            total += h.amount;
        }
        if (total < settings.threshold)
        {
            return;
        }

        // Away from the hit that crossed the threshold, plus up.
        Vector3 away = transform.position - info.sourcePosition;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = -transform.forward;
        }
        Clear();
        head.Detach(away.normalized * settings.knockForce + Vector3.up * settings.knockUpForce);
    }

    // Picked up again or respawned: start fresh, and give a moment before it can come off again.
    private void HandleReattached()
    {
        Clear();
        graceUntil = Time.time + settings.grace;
    }

    private void Clear()
    {
        recentHits.Clear();
    }
}
