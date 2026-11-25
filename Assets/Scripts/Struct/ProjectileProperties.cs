using UnityEngine;

/// <summary>
/// Everything one throw needs, captured once per frame by <see cref="HeadLauncher"/>.
/// The same snapshot feeds the dot indicator and the real launch, so the predicted path
/// and the real flight start from identical numbers.
/// </summary>
public struct ProjectileProperties
{
    /// <summary>World position of the head's centre at launch.</summary>
    public Vector3 initialPosition;

    /// <summary>Velocity the head leaves with (impulse / mass, plus the body's velocity).</summary>
    public Vector3 initialVelocity;

    /// <summary>The head Rigidbody's linear damping.</summary>
    public float linearDamping;

    /// <summary>World radius of the head's sphere collider (m).</summary>
    public float radius;

    /// <summary>Layers the head can collide with (physics collision matrix plus the Rigidbody/collider layer overrides).</summary>
    public int collisionMask;

    /// <summary>The player's root. Its colliders never stop the path; the real head ignores them too.</summary>
    public Transform ignoreRoot;

    /// <summary>The head's own Rigidbody, skipped by the path's collision check.</summary>
    public Rigidbody ignoreBody;
}
