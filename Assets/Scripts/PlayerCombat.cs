using UnityEngine;
using UnityEngine.InputSystem;

// боевая система игрока (меч), вид от третьего лица
// скрипт вешать на игрока
public class PlayerCombat : MonoBehaviour
{
    public Animator animator;
    public Transform attackPoint; // пустой объект перед игроком, оттуда считается удар
    public float attackRange = 1.2f;
    public LayerMask enemyLayers; // слой врагов, чтобы не бить самого себя

    public int damage = 20;
    public float attackCooldown = 0.6f; // сколько ждать между ударами
    public float comboResetTime = 1f;   // если долго не бить, комбо сбрасывается

    public bool isBlocking = false;

    float nextAttackTime = 0f;
    int comboStep = 0;
    float lastAttackTime;

    void Update()
    {
        // блок на правую кнопку мыши
        if (Mouse.current.rightButton.isPressed)
        {
            isBlocking = true;
        }
        else
        {
            isBlocking = false;
        }

        if (animator != null)
        {
            animator.SetBool("Block", isBlocking);
        }

        // сброс комбо
        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        // атака на левую кнопку мыши (во время блока бить нельзя)
        if (Mouse.current.leftButton.wasPressedThisFrame && !isBlocking)
        {
            if (Time.time >= nextAttackTime)
            {
                Attack();
                nextAttackTime = Time.time + attackCooldown;
            }
        }
    }

    void Attack()
    {
        comboStep++;
        if (comboStep > 3)
        {
            comboStep = 1;
        }
        lastAttackTime = Time.time;

        // в аниматоре надо сделать триггеры Attack1, Attack2, Attack3
        if (animator != null)
        {
            animator.SetTrigger("Attack" + comboStep);
        }

        // урон чуть позже, чтобы совпало с моментом удара в анимации
        Invoke("DealDamage", 0.25f);
    }

    void DealDamage()
    {
        Collider[] hitEnemies = Physics.OverlapSphere(attackPoint.position, attackRange, enemyLayers);

        foreach (Collider enemy in hitEnemies)
        {
            Health hp = enemy.GetComponent<Health>();
            if (hp != null)
            {
                // третий удар в комбо сильнее
                if (comboStep == 3)
                {
                    hp.TakeDamage(damage * 2);
                }
                else
                {
                    hp.TakeDamage(damage);
                }
                Debug.Log("попал по " + enemy.name);
            }
        }
    }

    // рисует красную сферу удара в редакторе, когда игрок выделен
    void OnDrawGizmosSelected()
    {
        if (attackPoint == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}
