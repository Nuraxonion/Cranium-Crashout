using UnityEngine;

/// <summary>
/// All stats and tuning values of one enemy type. One asset per type (e.g. SwordsmanData),
/// shared by every enemy of that type.
/// </summary>
[CreateAssetMenu(fileName = "EnemyData", menuName = "Cranium Crashout/Enemy Data")]
public class EnemyData : ScriptableObject
{
    [Header("Movement")]
    [Tooltip("Speed while wandering and walking back home (m/s).")]
    public float walkSpeed = 1.5f;

    [Tooltip("Speed while approaching the player in combat (m/s).")]
    public float runSpeed = 3.5f;

    [Tooltip("How fast the enemy turns (degrees per second).")]
    public float turnSpeed = 360f;

    [Tooltip("NavMeshAgent acceleration (m/s²).")]
    public float acceleration = 12f;

    [Tooltip("Counts as 'arrived' within this distance of a wander point or of home (m).")]
    public float arriveDistance = 0.3f;

    [Header("Wander")]
    [Tooltip("Random wander points are picked within this distance of the spawn point (m).")]
    public float wanderRadius = 5f;

    [Tooltip("Shortest pause between two wander points (s).")]
    public float wanderPauseMin = 2f;

    [Tooltip("Longest pause between two wander points (s).")]
    public float wanderPauseMax = 5f;

    [Header("Detection")]
    [Tooltip("How far the sight cone reaches (m).")]
    public float sightRange = 12f;

    [Tooltip("Full opening angle of the sight cone (degrees).")]
    [Range(0f, 360f)] public float sightAngle = 110f;

    [Tooltip("Height of the eyes above the enemy's feet (m), i.e. above the NavMesh. Sight raycasts start here. " +
             "About head height, so the enemy sees over tables and chairs.")]
    public float eyeHeight = 1.6f;

    [Tooltip("The sight ray aims this far below the top of the player's collider (m), i.e. at the upper body.")]
    public float sightAimBelowTop = 0.3f;

    [Tooltip("The player is noticed from any angle within this distance, if nothing blocks the view (m).")]
    public float proximityRadius = 2.5f;

    [Tooltip("Layers that block the view: walls and solid level geometry (Default, Environment). " +
             "Leave Props (tables, chairs) out so enemies see over them. " +
             "The player must be on one of these layers too, or it counts as never blocked.")]
    public LayerMask sightBlockers = 1 << 0; // Default

    [Tooltip("Pause between noticing the player and attacking (s). The '!' shows during it.")]
    public float reactionDelay = 0.3f;

    [Tooltip("How long the '!' stays above the head (s).")]
    public float alertIndicatorDuration = 1f;

    [Tooltip("Allies within this distance join the fight when this enemy notices the player (m). " +
             "Only allies with a clear view of this enemy (nothing on sightBlockers in between) hear it.")]
    public float groupAlertRadius = 5f;

    [Header("Leash")]
    [Tooltip("The enemy gives up when the player is further than this from the enemy's spawn point (m).")]
    public float leashRadius = 10f;

    [Tooltip("The enemy gives up when it hasn't seen the player for this long (s). " +
             "Until then it runs to the last known position and searches there.")]
    public float lostSightTimeout = 5f;

    [Header("Search (lost sight in combat)")]
    [Tooltip("Out of sight for this long before the enemy stops fighting and goes to the last known position (s). " +
             "Stops a wind-up from breaking when the player is hidden for a frame or two.")]
    public float searchStartDelay = 0.3f;

    [Tooltip("Speed while running to the last known position (m/s).")]
    public float searchSpeed = 3.5f;

    [Tooltip("How fast the enemy looks around at the last known position (degrees per second).")]
    public float searchTurnSpeed = 120f;

    [Header("Melee attack")]
    [Tooltip("The wind-up starts when the player is this close (m).")]
    public float attackRange = 2f;

    [Tooltip("Damage of one swing.")]
    public float attackDamage = 15f;

    [Tooltip("Radius of the hit check around the attack point (m).")]
    public float attackHitRadius = 1f;

    [Tooltip("Layers the hit check looks at. Only the player's Health takes damage.")]
    public LayerMask targetLayers = 1 << 0; // Default

    [Tooltip("Telegraph time before the swing hits (s).")]
    public float windupDuration = 0.6f;

    [Tooltip("How fast the enemy keeps turning toward the player during the wind-up (degrees per second). Low = dodgeable.")]
    public float windupTurnSpeed = 90f;

    [Tooltip("Shortest pause after a swing (s).")]
    public float recoveryMin = 1.2f;

    [Tooltip("Longest pause after a swing (s).")]
    public float recoveryMax = 2f;

    [Tooltip("How far the enemy steps back after a swing, if it doesn't strafe (m).")]
    public float backstepDistance = 1.5f;

    [Header("Circling (no attack slot)")]
    [Tooltip("Closest distance to the player while waiting for an attack slot (m).")]
    public float circleDistanceMin = 4f;

    [Tooltip("Furthest distance to the player while waiting for an attack slot (m).")]
    public float circleDistanceMax = 5f;

    [Tooltip("Speed while circling or strafing (m/s).")]
    public float circleSpeed = 2f;

    [Tooltip("How far ahead on the circle the next waypoint lies (degrees). Bigger = moves around the player faster.")]
    public float circleLeadAngle = 30f;

    [Header("Stagger")]
    [Tooltip("Stagger limit = MaxHealth × this. Damage fills the meter; full meter = stagger.")]
    public float staggerFactor = 0.5f;

    [Tooltip("Share of the stagger limit the meter drains per second.")]
    [Range(0f, 1f)] public float staggerDrainPercent = 0.2f;

    [Tooltip("How long a stagger lasts (s).")]
    public float staggerDuration = 1.5f;

    [Header("Hit reaction")]
    [Tooltip("Knockback speed on a hit (m/s).")]
    public float knockbackStrength = 6f;

    [Tooltip("How fast the knockback fades out (m/s lost per second).")]
    public float knockbackDecay = 24f;

    [Tooltip("How long the hit flash lasts (s).")]
    public float hitFlashDuration = 0.12f;

    public Color hitFlashColor = Color.white;

    [Tooltip("Colour the body pulses to during the wind-up. Only for enemies without a Telegraph Model (Archer); " +
             "with one, only the weapon blinks (Weapon Blink settings).")]
    public Color windupColor = new Color(1f, 0.45f, 0f);

    [Tooltip("Body pulses per second during the wind-up (enemies without a Telegraph Model).")]
    public float windupPulseFrequency = 5f;

    [Tooltip("Colour the weapon lights up in during the wind-up (emission; enemies with a Telegraph Model, e.g. the Swordsman).")]
    [ColorUsage(false, true)]
    public Color weaponBlinkColor = Color.white;

    [Tooltip("Brightness of the weapon blink (x Weapon Blink Color). Above 1 it glows where the level has bloom.")]
    public float weaponBlinkIntensity = 2f;

    [Tooltip("Weapon blinks per second during the wind-up. Each blink starts 'on'; 5 = three blinks in a 0.6 s wind-up.")]
    public float weaponBlinkFrequency = 5f;

    [Header("Stun")]
    [Tooltip("Stun length when Stun() is called without a duration (s).")]
    public float stunDuration = 1f;

    [Header("Death (no ragdoll)")]
    [Tooltip("Mass of the Rigidbody added to the body on death (kg).")]
    public float corpseMass = 1f;

    [Tooltip("Push away from the last hit (impulse).")]
    public float deathImpulse = 2.5f;

    [Tooltip("Height above the pivot where the push is applied (m). Higher = tips over more.")]
    public float deathImpulseHeight = 0.8f;
}
