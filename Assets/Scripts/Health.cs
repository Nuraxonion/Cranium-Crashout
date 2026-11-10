using UnityEditor.Experimental.GraphView;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float currentHealth;
    [SerializeField] private float coneAngle = 70f;
    private float threshold;
    void Awake()
    {
        currentHealth = maxHealth;
        threshold = Mathf.Cos(coneAngle * 0.5f * Mathf.Deg2Rad);
    } 
    private bool isBlocking = false;
    public void TakeDamage(DamageInfo info)
    {
        if (isBlocking)
        {
            if (IsInFrontCone(info.sourcePosition, threshold)) 
            Debug.unityLogger.Log("Damage Blocked");
            else CalculateDamageTaken(info);
        }
        else
        {
            CalculateDamageTaken(info);

            
        }
        if (currentHealth <= 0) OnDeath();
    }

    void OnDeath()
    {
        Debug.unityLogger.Log("Player is dead");
    }

    public void Blocking()
    {
        isBlocking = true;
    }
    public void NotBlocking()
    {
        isBlocking = false;
    }
    bool IsInFrontCone(Vector3 attackerPos, float threshold)
    {
        Vector3 toAttacker = attackerPos - transform.position;
        toAttacker.y = 0f;
        toAttacker.Normalize();

        float dot = Vector3.Dot(transform.forward, toAttacker);
        

        return dot >= threshold;
    }

    void CalculateDamageTaken(DamageInfo info)
    {
        currentHealth -= info.amount;
        Debug.Log($"Player Took {info.amount} damage. Hp: {currentHealth}");
    }
}
