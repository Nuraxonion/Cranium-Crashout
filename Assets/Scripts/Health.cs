using UnityEngine;

// здоровье, вешать и на игрока и на врагов
public class Health : MonoBehaviour
{
    public int maxHealth = 100;
    int currentHealth;

    public Animator animator; // можно оставить пустым

    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        // если это игрок и он держит блок, урон меньше
        PlayerCombat pc = GetComponent<PlayerCombat>();
        if (pc != null && pc.isBlocking)
        {
            amount = amount / 4;
        }

        currentHealth -= amount;
        Debug.Log(gameObject.name + " hp: " + currentHealth);

        if (animator != null)
        {
            animator.SetTrigger("Hit");
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        Debug.Log(gameObject.name + " умер");

        if (animator != null)
        {
            animator.SetBool("Dead", true);
        }

        GetComponent<Collider>().enabled = false;
        this.enabled = false;
        Destroy(gameObject, 3f); // удалить через 3 секунды
    }
}
