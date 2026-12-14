using UnityEngine;

// Settings for the archer.
// It gets ALL settings from EnemyData (speed, sight, recovery...) and adds two of its own.
// The archer also uses some EnemyData settings in its own way:
//   attackRange    = how far the archer can shoot
//   attackDamage   = damage of one arrow
//   windupDuration = how long the archer aims before shooting
[CreateAssetMenu(fileName = "ArcherData", menuName = "Cranium Crashout/Archer Data")]
public class ArcherData : EnemyData
{
    [Header("Archer")]
    public float retreatDistance = 4f; // player closer than this -> archer walks back
    public float arrowSpeed = 15f;     // how fast the arrow flies (m/s)
}
