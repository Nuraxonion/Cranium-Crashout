using UnityEngine;

/// <summary>
/// End of a level: when the player walks into this trigger, the level counts as finished
/// (<see cref="SaveManager.FinishLevel"/>): the next level loads and is saved at its start;
/// after the last level the game saves and returns to the main menu.
///
/// Setup for level designers: an empty GameObject at the exit with a Box Collider
/// (Is Trigger on, set automatically when the component is added) and this component.
/// The level order is set in <see cref="SceneNames"/>.
/// </summary>
[RequireComponent(typeof(Collider))]
public class LevelExit : MonoBehaviour
{
    const string PlayerTag = "Player";

    private bool used;

    private void Reset()
    {
        Collider trigger = GetComponent<Collider>();
        if (trigger != null)
        {
            trigger.isTrigger = true;
        }
    }

    private void Awake()
    {
        Collider trigger = GetComponent<Collider>();
        if (trigger != null && !trigger.isTrigger)
        {
            Debug.LogWarning($"LevelExit '{name}': its collider isn't a trigger, so the player can't walk into it.", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Only the Player root is tagged, so the thrown head and enemies don't count.
        if (used || !other.CompareTag(PlayerTag))
        {
            return;
        }
        Health health = other.GetComponentInParent<Health>();
        if (health != null && health.IsDead)
        {
            return;
        }

        if (SaveManager.Instance != null)
        {
            used = SaveManager.Instance.FinishLevel();
        }
        else if (SceneLoader.Instance != null && !SceneLoader.Instance.IsLoading)
        {
            string next = SceneNames.NextLevel(SceneLoader.ActiveSceneName);
            SceneLoader.Instance.Load(next ?? SceneNames.MainMenu);
            used = true;
        }
    }

    // Scene view only: shows the exit area.
    private void OnDrawGizmos()
    {
        Collider trigger = GetComponent<Collider>();
        if (trigger == null)
        {
            return;
        }
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.25f);
        Bounds bounds = trigger.bounds;
        Gizmos.DrawCube(bounds.center, bounds.size);
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.9f);
        Gizmos.DrawWireCube(bounds.center, bounds.size);
    }
}
