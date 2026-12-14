using UnityEngine;

public enum BuffType
{
    MoveSpeed,
    AttackSpeed,
    Damage,
}

/// <summary>
/// The player's temporary buffs (from the crystals). Buffs never change the base values on
/// PlayerMovement / PlayerCombat (which weapons and the Inspector set): those scripts multiply
/// with <see cref="Multiplier"/> when they use them, so ending a buff can't leave a value behind.
///
/// - One buff per type. Using the same kind again refreshes its duration (and keeps the stronger
///   multiplier) instead of stacking.
/// - Regen heals a fixed amount per tick; a new Regen restarts the ticks.
/// - Timers run on game time, so they freeze while paused.
/// - Dying clears every buff and stops Regen.
///
/// Added to the player root on first use (<see cref="For"/>), so no scene needs it.
/// </summary>
public class PlayerBuffs : MonoBehaviour
{
    private struct TimedBuff
    {
        public float Multiplier;
        public float EndTime;
    }

    private readonly TimedBuff[] buffs = new TimedBuff[System.Enum.GetValues(typeof(BuffType)).Length];

    private Health health;
    private float regenAmount;
    private float regenInterval;
    private int regenTicksLeft;
    private float nextRegenTime;

    /// <summary>The PlayerBuffs on the user (the Player root), added if missing. Null without a user.</summary>
    public static PlayerBuffs For(GameObject user)
    {
        if (user == null)
        {
            return null;
        }
        PlayerBuffs buffs = user.GetComponent<PlayerBuffs>();
        return buffs != null ? buffs : user.AddComponent<PlayerBuffs>();
    }

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDied += ClearAll;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDied -= ClearAll;
        }
    }

    /// <summary>Current multiplier of a buff type: 1 when it isn't active.</summary>
    public float Multiplier(BuffType type)
    {
        TimedBuff buff = buffs[(int)type];
        return Time.time < buff.EndTime ? buff.Multiplier : 1f;
    }

    /// <summary>Seconds left on a buff type (0 when it isn't active).</summary>
    public float TimeLeft(BuffType type)
    {
        return Mathf.Max(0f, buffs[(int)type].EndTime - Time.time);
    }

    /// <summary>Starts a buff, or refreshes it: the duration restarts and the stronger multiplier stays.</summary>
    public void Apply(BuffType type, float multiplier, float duration)
    {
        if (multiplier <= 0f || duration <= 0f || (health != null && health.IsDead))
        {
            return;
        }

        ref TimedBuff buff = ref buffs[(int)type];
        bool active = Time.time < buff.EndTime;
        buff.Multiplier = active ? Mathf.Max(buff.Multiplier, multiplier) : multiplier;
        buff.EndTime = Time.time + duration;
    }

    /// <summary>Heals amount every interval, ticks times. A new Regen replaces the running one.</summary>
    public void StartRegen(float amount, float interval, int ticks)
    {
        if (health == null || health.IsDead || amount <= 0f || ticks <= 0)
        {
            return;
        }

        regenAmount = amount;
        regenInterval = Mathf.Max(0.05f, interval);
        regenTicksLeft = ticks;
        nextRegenTime = Time.time + regenInterval;
    }

    /// <summary>Ends every buff and Regen (on death, also usable on respawn or load).</summary>
    public void ClearAll()
    {
        for (int i = 0; i < buffs.Length; i++)
        {
            buffs[i] = default;
        }
        regenTicksLeft = 0;
    }

    private void Update()
    {
        if (regenTicksLeft <= 0 || Time.time < nextRegenTime)
        {
            return;
        }

        regenTicksLeft--;
        nextRegenTime += regenInterval;
        if (health != null)
        {
            health.Heal(regenAmount);
        }
    }
}
