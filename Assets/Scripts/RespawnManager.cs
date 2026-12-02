using UnityEngine;
using System.Collections;
public class RespawnManager : MonoBehaviour
{
    
   private Checkpoint currentCheckpoint;
   [SerializeField] private Health health;
   [SerializeField] private PlayerMovement movement;
   [SerializeField] private float respawnDelay = 2f;
   [Tooltip("Seconds after respawning in which the player takes no damage.")]
   [SerializeField, Min(0f)] private float invulnerableSeconds = 5f;
   [Tooltip("Optional. Filled from the HeadLauncher on this GameObject if left empty.")]
   [SerializeField] private HeadController headController;
   [Tooltip("Optional. Filled from the HeadLauncher on this GameObject if left empty.")]
   [SerializeField] private ThirdPersonCamera cameraRig;
   private bool respawning;
   
   
   private Vector3 startPosition;
   private Quaternion startRotation;
   private CharacterController characterController;

   void OnEnable()  => health.OnDied += RespawnPlayer;
   void OnDisable() => health.OnDied -= RespawnPlayer;
   void Awake()
   {
       // Fill empty Inspector fields from this GameObject, so a missing assignment
       // can't crash OnEnable (which runs right after Awake).
       if (health == null) health = GetComponent<Health>();
       if (movement == null) movement = GetComponent<PlayerMovement>();
       characterController = GetComponent<CharacterController>();

       // The head is no child of the body while it is thrown, so ask the launcher for it.
       // HeadLauncher holds the same head and camera references the throw uses.
       HeadLauncher launcher = GetComponent<HeadLauncher>();
       if (launcher != null)
       {
           if (headController == null) headController = launcher.HeadController;
           if (cameraRig == null) cameraRig = launcher.CameraRig;
       }

       // Fallback: respawn where the player started
       startPosition = transform.position;
       startRotation = transform.rotation;
   }
   public void setCheckPoint(Checkpoint checkpoint)
   {
      if (checkpoint == null) return;

      // Walking through the same checkpoint again (or respawning inside its trigger)
      // changes nothing, so don't set it again or log it again.
      if (checkpoint == currentCheckpoint) return;

      // A dead body sliding into a trigger during the respawn delay shouldn't count.
      if (health != null && health.IsDead) return;

      // Rule: the LAST checkpoint touched wins, as long as its level is the same or higher.
      // A lower level is ignored, so walking back to an older checkpoint doesn't move the respawn.
      if (currentCheckpoint == null ||checkpoint.CheckPointLevel >= currentCheckpoint.CheckPointLevel)
      {
          currentCheckpoint = checkpoint;
          Debug.unityLogger.Log("Check Point Set!");
      }
    
      
   }
   
   void RespawnPlayer()
   {
       if (respawning) return;          // ignore duplicate death events
       StartCoroutine(RespawnRoutine());
   }

   IEnumerator RespawnRoutine()
   {
       respawning = true;
       yield return new WaitForSeconds(respawnDelay);
       
       movement.ResetMovement();

       // A thrown head would stay where it landed. Put it back on the neck BEFORE the
       // teleport: as a child of the body it then moves along with it.
       if (headController != null) headController.Reattach();

       Vector3 pos = currentCheckpoint ? currentCheckpoint.RespawnLocation.position : startPosition;
       Quaternion rot = currentCheckpoint ? currentCheckpoint.RespawnLocation.rotation : startRotation;
       Debug.unityLogger.Log($"Player Respawned {currentCheckpoint} pos : {pos} rot : {rot}");
       Teleport(pos, rot);

       // Cut the camera to the new spot, looking the way the respawn point faces. Without
       // this it would glide across the level and keep its old viewing direction.
       if (cameraRig != null) cameraRig.SnapToTarget(rot.eulerAngles.y);

       health.Revive(invulnerableSeconds);

       respawning = false;
   }

   void Teleport(Vector3 pos, Quaternion rot)
   {
       // The CharacterController keeps its own copy of the position inside the physics engine.
       // Auto Sync Transforms is off in this project, so its next Move() would put the player
       // back where they died. Turning it off and on again makes it take the new position.
       if (characterController != null) characterController.enabled = false;
       transform.SetPositionAndRotation(pos, rot);
       if (characterController != null) characterController.enabled = true;
   }

   
}
