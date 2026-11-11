using System.Collections.Generic;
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

    // Stub: blocking lives on the block branch. Remove when merged.
    public bool isBlocking => false;

    float nextAttackTime = 0f;
    int comboStep = 0;
    float lastAttackTime;

    void Awake()
    {
        if (attackPoint == null)
        {
            Debug.LogWarning("PlayerCombat on " + name + ": Attack Point is not assigned, attacks are disabled.", this);
        }
    }

    void Update()
    {
        // сброс комбо
        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        // no mouse (e.g. gamepad only)
        if (Mouse.current == null)
            return;

        // атака на левую кнопку мыши
        if (Mouse.current.leftButton.wasPressedThisFrame)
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
        // warning is logged once in Awake
        if (attackPoint == null)
            return;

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

        // collect each Health once, even if several of its colliders were hit
        HashSet<Health> targets = new HashSet<Health>();

        foreach (Collider enemy in hitEnemies)
        {
            Health hp = enemy.GetComponentInParent<Health>();
            // !hp.enabled relies on Health.Die() disabling the component.
            // Replace with IsDead once the health branch is merged.
            if (hp != null && hp.enabled)
            {
                targets.Add(hp);
            }
        }

        foreach (Health hp in targets)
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
            Debug.Log("попал по " + hp.name);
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
