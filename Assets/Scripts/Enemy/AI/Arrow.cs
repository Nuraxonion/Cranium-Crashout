using UnityEngine;

// Arrow: flies forward, hurts the player, disappears when it hits something.
// The arrow prefab needs: a Rigidbody and a Collider with "Is Trigger" turned on.
[RequireComponent(typeof(Rigidbody))]
public class Arrow : MonoBehaviour
{
    float damage;

    void OnEnable()
    {
        RespawnManager.PlayerRespawned += Remove; // no arrows left in the air after a respawn
    }

    void OnDisable()
    {
        RespawnManager.PlayerRespawned -= Remove;
    }

    void Remove()
    {
        Destroy(gameObject);
    }

    // the archer calls this right after creating the arrow
    public void Setup(float speed, float arrowDamage)
    {
        damage = arrowDamage;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.useGravity = false;                     // flies straight, doesn't fall
        rb.linearVelocity = transform.forward * speed;

        Destroy(gameObject, 5f); // remove after 5 seconds if it hits nothing
    }

    void OnTriggerEnter(Collider other)
    {
        // don't hit enemies (also not the archer who shot it)
        if (other.GetComponentInParent<EnemyBase>() != null)
        {
            return;
        }

        // ignore other triggers (for example damage boxes)
        if (other.isTrigger)
        {
            return;
        }

        // hit something with health (the player) -> do damage
        Health health = other.GetComponentInParent<Health>();
        if (health != null && !health.IsDead)
        {
            DamageInfo info = new DamageInfo();
            info.amount = damage;
            info.sourcePosition = transform.position - transform.forward; // where the arrow came from (for blocking)
            health.TakeDamage(info);
        }

        // hit the player or a wall -> the arrow is gone
        Destroy(gameObject);
    }
}
