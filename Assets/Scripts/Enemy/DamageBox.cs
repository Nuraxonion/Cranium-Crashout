using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class DamageBox : MonoBehaviour
{
    Transform AttackerTransform;
    void Awake()=>AttackerTransform = transform.parent;
    private void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Player")
        {
            // Collider may be on a child, so search upward
            Health health = other.GetComponentInParent<Health>();
            if (health == null) return;

            // Don't hurt yourself or other enemies
            if (health.gameObject.transform == AttackerTransform) return;
            Debug.Log("player hit " + other.name);
            health.TakeDamage(CreateDamageInfo());

        }
    }
    DamageInfo CreateDamageInfo()
    {
        DamageInfo damageInfo = new DamageInfo();
        damageInfo.amount = 1;
        damageInfo.sourcePosition = AttackerTransform.transform.position;
        return damageInfo;
    }
}

