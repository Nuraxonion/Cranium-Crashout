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

    // Scene view only: shows the trigger area and where/which way the player respawns,
    // so level designers can place checkpoints without entering Play mode.
    void OnDrawGizmos()
    {
        const float SphereRadius = 0.3f;
        const float ArrowLength = 1.2f;
        const float ArrowHeadSize = 0.3f;

        // Trigger area, drawn in the collider's own space so rotation and scale match.
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Gizmos.color = new Color(0f, 1f, 0.4f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        // Respawn point and facing arrow (the player's forward after respawning).
        Transform spawn = RespawnLocation;
        Vector3 start = spawn.position;
        Vector3 forward = Vector3.ProjectOnPlane(spawn.forward, Vector3.up).normalized;
        Vector3 tip = start + forward * ArrowLength;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(start, SphereRadius);
        Gizmos.DrawLine(start, tip);
        Gizmos.DrawLine(tip, tip - Quaternion.Euler(0f, 30f, 0f) * forward * ArrowHeadSize);
        Gizmos.DrawLine(tip, tip - Quaternion.Euler(0f, -30f, 0f) * forward * ArrowHeadSize);
    }
}
