using UnityEngine;

public struct DamageInfo
{
    public float amount;
    public Vector3 sourcePosition;
    public GameObject attacker;
    public bool unblockable;

    /// <summary>No horizontal push for this hit (player and enemies). Default false: the usual knockback.</summary>
    public bool noKnockback;

    /// <summary>Player only: a short upward bump (m/s) instead of a push, e.g. spikes. 0 = none.</summary>
    public float upwardBump;
}

