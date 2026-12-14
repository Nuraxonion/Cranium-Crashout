using UnityEngine;

// Archer enemy.
// In combat it: keeps distance -> aims -> shoots an arrow -> walks to the side -> again.
// Everything else (wandering, seeing the player, stun, death) is done by EnemyBase.
public class ArcherEnemy : EnemyBase
{
    public Transform shootPoint;   // where the arrow appears (empty object in front of the archer)
    public GameObject arrowPrefab; // arrow prefab with the Arrow script

    // what the archer is doing right now
    enum Phase { Move, Aim, Rest }
    Phase phase = Phase.Move;

    float timer;           // time when the current phase ends
    float retreatTimer;    // how long the archer has been walking back
    int sideDirection = 1; // 1 = walk around the player to the right, -1 = to the left

    ArcherData archerData;

    // archers have their own attack slots, so swordsmen don't wait for an aiming archer
    public override AttackKind AttackKind => AttackKind.Ranged;

    protected override void Awake()
    {
        base.Awake();

        // the archer needs ArcherData, not normal EnemyData
        archerData = Data as ArcherData;
        if (archerData == null)
        {
            Debug.LogError(name + " needs an ArcherData asset!");
            enabled = false;
        }
    }

    protected override void OnCombatStarted()
    {
        phase = Phase.Move;
    }

    protected override void OnCombatInterrupted()
    {
        // archer got stunned or lost the player -> stop aiming
        phase = Phase.Move;
    }

    // EnemyBase calls this every frame during combat
    protected override void TickCombat()
    {
        if (phase == Phase.Move)
        {
            MovePhase();
        }
        else if (phase == Phase.Aim)
        {
            AimPhase();
        }
        else if (phase == Phase.Rest)
        {
            RestPhase();
        }
    }

    void MovePhase()
    {
        FaceTarget(Data.turnSpeed);
        float distance = DistanceToTarget;

        // player is too close -> walk backwards
        // (but max 1.5 seconds, so the archer doesn't get stuck in a corner forever)
        if (distance < archerData.retreatDistance && retreatTimer < 1.5f)
        {
            retreatTimer += Time.deltaTime;
            Vector3 away = transform.position - Target.position;
            away.y = 0;
            MoveTo(transform.position + away.normalized * 3f, Data.runSpeed);
            return;
        }

        // player is too far -> walk closer
        if (distance > Data.attackRange)
        {
            MoveTo(Target.position, Data.runSpeed);
            return;
        }

        // another enemy is attacking right now -> walk around the player and wait
        if (!TryGetAttackSlot())
        {
            Orbit(distance, sideDirection, Data.circleSpeed);
            return;
        }

        // start aiming
        StopMoving();
        SetTelegraph(true); // the archer flashes, so the player knows a shot is coming
        retreatTimer = 0;
        phase = Phase.Aim;
        timer = Time.time + Data.windupDuration;
    }

    void AimPhase()
    {
        // turn slowly while aiming, so the player can dodge to the side
        FaceTarget(Data.windupTurnSpeed);

        if (Time.time >= timer)
        {
            Shoot();
        }
    }

    void Shoot()
    {
        SetTelegraph(false);

        if (shootPoint != null && arrowPrefab != null && Target != null)
        {
            // aim at the middle of the player's body
            Vector3 aim = Target.position;
            Collider playerCollider = Target.GetComponent<Collider>();
            if (playerCollider != null)
            {
                aim = playerCollider.bounds.center;
            }

            Vector3 direction = aim - shootPoint.position;
            GameObject arrow = Instantiate(arrowPrefab, shootPoint.position, Quaternion.LookRotation(direction));
            Arrow arrowScript = arrow.GetComponent<Arrow>();
            if (arrowScript != null)
            {
                arrowScript.Setup(archerData.arrowSpeed, Data.attackDamage);
            }
            else
            {
                // wrong prefab assigned: warn instead of crashing, and don't leave a frozen arrow behind
                Debug.LogWarning(name + ": the Arrow Prefab has no Arrow script, so nothing is shot.", this);
                Destroy(arrow);
            }
        }
        else if (shootPoint == null || arrowPrefab == null)
        {
            Debug.LogWarning(name + ": Shoot Point or Arrow Prefab is empty!", this);
        }

        // let other enemies attack now, and rest for a moment
        ReleaseAttackSlot();
        phase = Phase.Rest;
        timer = Time.time + Random.Range(Data.recoveryMin, Data.recoveryMax);
        sideDirection = Random.value < 0.5f ? -1 : 1;
    }

    void RestPhase()
    {
        // walk around the player for a bit after shooting
        FaceTarget(Data.turnSpeed);
        Orbit(DistanceToTarget, sideDirection, Data.circleSpeed);

        if (Time.time >= timer)
        {
            phase = Phase.Move;
        }
    }
}
