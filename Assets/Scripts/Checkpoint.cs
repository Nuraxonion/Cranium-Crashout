using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    const string PlayerTag = "Player";

    [Tooltip("Higher levels replace lower ones. A lower level than the current checkpoint is ignored.")]
    [SerializeField] private int checkPointLevel = 1;

    [Tooltip("Where (and facing which way) the player respawns. Falls back to this checkpoint's own transform if empty.")]
    [SerializeField] private Transform respawnLocation;

    public int CheckPointLevel => checkPointLevel;

    /// <summary>The respawn point, or this checkpoint itself if none is assigned.</summary>
    public Transform RespawnLocation => respawnLocation != null ? respawnLocation : transform;

    void Awake()
    {
        if (respawnLocation == null)
        {
            Debug.LogWarning($"Checkpoint '{name}' has no Respawn Location assigned; the player will respawn at the checkpoint itself.", this);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        // CompareTag is faster than other.tag == and logs an error if the tag doesn't exist.
        // Only the Player root is tagged, so the thrown head and enemies don't count.
        if (!other.CompareTag(PlayerTag)) return;

        RespawnManager manager = other.GetComponentInParent<RespawnManager>();
        if (manager == null)
        {
            Debug.LogWarning($"Checkpoint '{name}': '{other.name}' is tagged {PlayerTag} but has no RespawnManager.", this);
            return;
        }

        manager.setCheckPoint(this);
    }
}
