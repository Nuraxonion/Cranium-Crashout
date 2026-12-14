using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Which attack slots an enemy uses (see <see cref="AttackCoordinator"/>).</summary>
public enum AttackKind
{
    Melee,
    Ranged,
}

/// <summary>
/// Limits how many enemies may attack the player at the same time. An enemy asks for a slot
/// before it approaches, and gives it back after its swing. Enemies without a slot circle.
/// Melee and ranged enemies have separate slots, so swordsmen never wait for an aiming archer.
/// One per scene.
/// </summary>
public class AttackCoordinator : MonoBehaviour
{
    [Tooltip("How many melee enemies (swordsmen) may attack the player at once.")]
    [FormerlySerializedAs("maxAttackers")]
    [SerializeField] private int maxMeleeAttackers = 2;

    [Tooltip("How many ranged enemies (archers) may aim at the player at once.")]
    [SerializeField] private int maxRangedAttackers = 1;

    private readonly List<EnemyBase> meleeAttackers = new List<EnemyBase>();
    private readonly List<EnemyBase> rangedAttackers = new List<EnemyBase>();

    /// <summary>The coordinator of the loaded scene, or null if there is none.</summary>
    public static AttackCoordinator Instance { get; private set; }

    public int AttackerCount => meleeAttackers.Count + rangedAttackers.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("More than one AttackCoordinator in the scene. Only the first is used.", this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Gives the enemy an attack slot of its kind if one is free. True if it has one now.</summary>
    public bool TryAcquire(EnemyBase enemy)
    {
        List<EnemyBase> attackers = ListFor(enemy);

        // Dead or disabled enemies give their slot back in OnDisable; this is just a safety net.
        attackers.RemoveAll(a => a == null || !a.isActiveAndEnabled);

        if (attackers.Contains(enemy))
        {
            return true;
        }
        if (attackers.Count >= MaxFor(enemy))
        {
            return false;
        }

        attackers.Add(enemy);
        return true;
    }

    public void Release(EnemyBase enemy)
    {
        meleeAttackers.Remove(enemy);
        rangedAttackers.Remove(enemy);
    }

    private List<EnemyBase> ListFor(EnemyBase enemy)
    {
        return enemy.AttackKind == AttackKind.Ranged ? rangedAttackers : meleeAttackers;
    }

    private int MaxFor(EnemyBase enemy)
    {
        return enemy.AttackKind == AttackKind.Ranged ? maxRangedAttackers : maxMeleeAttackers;
    }
}
