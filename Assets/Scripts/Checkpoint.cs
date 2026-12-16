using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    const string PlayerTag = "Player";

    [Tooltip("Higher levels replace lower ones. A lower level than the current checkpoint is ignored.")]
    [SerializeField] private int checkPointLevel = 1;

    [Tooltip("Where (and facing which way) the player respawns. Falls back to this checkpoint's own transform if empty.")]
    [SerializeField] private Transform respawnLocation;

    [Tooltip("Optional unique name the save system stores (e.g. \"Hall_2\"). Empty = the object's path in the Hierarchy, which changes if the object is renamed or moved.")]
    [SerializeField] private string checkpointId;

    [Tooltip("Optional. The lantern that lights up once this checkpoint is reached. Empty = the first CheckpointLantern among this object's children (place CheckpointLantern.prefab as a child).")]
    [SerializeField] private CheckpointLantern lantern;

    public int CheckPointLevel => checkPointLevel;

    /// <summary>Reached in this playthrough of the level (its lantern is lit).</summary>
    public bool IsActivated { get; private set; }

    /// <summary>
    /// Marks the checkpoint as reached and lights its lantern. Instant = no fade (after loading a save).
    /// Called by <see cref="RespawnManager"/>; does nothing if it already is.
    /// </summary>
    public void SetActivated(bool instant)
    {
        if (IsActivated)
        {
            return;
        }
        IsActivated = true;
        if (lantern != null)
        {
            lantern.TurnOn(instant);
        }
    }

    /// <summary>Identifies this checkpoint in save files: the Checkpoint Id field, or the Hierarchy path.</summary>
    public string Id => !string.IsNullOrWhiteSpace(checkpointId) ? checkpointId.Trim() : HierarchyPath(transform);

    static string HierarchyPath(Transform t)
    {
        string path = t.name;
        for (Transform parent = t.parent; parent != null; parent = parent.parent)
        {
            path = parent.name + "/" + path;
        }
        return path;
    }

    /// <summary>The respawn point, or this checkpoint itself if none is assigned.</summary>
    public Transform RespawnLocation => respawnLocation != null ? respawnLocation : transform;

    void Awake()
    {
        if (lantern == null)
        {
            lantern = GetComponentInChildren<CheckpointLantern>(true);
        }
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
