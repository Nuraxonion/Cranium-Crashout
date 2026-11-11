using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Limits how many enemies may attack the player at the same time. An enemy asks for a slot
/// before it approaches, and gives it back after its swing. Enemies without a slot circle.
/// One per scene.
/// </summary>
public class AttackCoordinator : MonoBehaviour
{
    [Tooltip("How many enemies may attack the player at once.")]
    [SerializeField] private int maxAttackers = 2;

    private readonly List<EnemyBase> attackers = new List<EnemyBase>();

    /// <summary>The coordinator of the loaded scene, or null if there is none.</summary>
    public static AttackCoordinator Instance { get; private set; }

    public int AttackerCount => attackers.Count;
    public int MaxAttackers => maxAttackers;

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

    /// <summary>Gives the enemy an attack slot if one is free. True if it has one now.</summary>
    public bool TryAcquire(EnemyBase enemy)
    {
        // Dead or disabled enemies give their slot back in OnDisable; this is just a safety net.
        attackers.RemoveAll(a => a == null || !a.isActiveAndEnabled);

        if (attackers.Contains(enemy))
        {
            return true;
        }
        if (attackers.Count >= maxAttackers)
        {
            return false;
        }

        attackers.Add(enemy);
        return true;
    }

    public void Release(EnemyBase enemy)
    {
        attackers.Remove(enemy);
    }
}
