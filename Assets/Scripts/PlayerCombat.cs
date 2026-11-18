using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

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

    float nextAttackTime = 0f;
    int comboStep = 0;
    float lastAttackTime;
    HeadLauncher headLauncher; // optional, so the throw click doesn't also swing the sword
    

    [SerializeField] private Mesh meshA;
    [SerializeField] private Mesh meshB;

    [SerializeField] private MeshFilter meshFilter;
    private Coroutine running;
    private Vector3 originalLocalPos;
    public Vector3 meshBOffset;
    [SerializeField] private Transform head;
    void Awake()
    {
        originalLocalPos = head.transform.localPosition + new Vector3(0,0.15f, -0.05f);
       
        headLauncher = GetComponent<HeadLauncher>();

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

        // left mouse throws the head while aiming
        if (headLauncher != null && headLauncher.IsAiming)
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
        SwitchTemporarily();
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
            if (hp != null && !hp.IsDead)
            {
                targets.Add(hp);
            }
        }

        DamageInfo info = new DamageInfo();
        // third hit in the combo is stronger
        info.amount = comboStep == 3 ? damage * 2 : damage;
        info.sourcePosition = transform.position; // the target's front-only block checks against this
        info.attacker = gameObject;
        info.unblockable = false;

        foreach (Health hp in targets)
        {
            hp.TakeDamage(info);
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
    public void SwitchTemporarily()
    {
        
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(SwitchRoutine());
    }

    private IEnumerator SwitchRoutine()
    {
        meshFilter.sharedMesh = meshB;
        head.transform.localPosition = originalLocalPos + meshBOffset;

        yield return new WaitForSeconds(1);

        meshFilter.sharedMesh = meshA;
        head.transform.localPosition = originalLocalPos;
        running = null;
    }
}
