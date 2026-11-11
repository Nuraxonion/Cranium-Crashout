using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// player combat system (sword), third-person view
// attach this script to the player
public class PlayerCombat : MonoBehaviour
{
    public Animator animator;
    public Transform attackPoint; // empty object in front of the player, the hit is measured from here
    public float attackRange = 1.2f;
    public LayerMask enemyLayers; // enemy layer, so the player does not hit themselves

    public int damage = 20;
    public float attackCooldown = 0.6f; // how long to wait between attacks
    public float comboResetTime = 1f;   // combo resets if you do not attack for this long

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
        // reset combo
        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        // no mouse (e.g. gamepad only)
        if (Mouse.current == null)
            return;

        // attack on left mouse button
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

        // the Animator needs triggers Attack1, Attack2, Attack3
        if (animator != null)
        {
            animator.SetTrigger("Attack" + comboStep);
        }

        // deal damage slightly later so it matches the hit moment in the animation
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
            // third hit in the combo is stronger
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

    // draws the red attack sphere in the editor when the player is selected
    void OnDrawGizmosSelected()
    {
        if (attackPoint == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}
