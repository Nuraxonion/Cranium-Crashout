using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
public class RespawnManager : MonoBehaviour
{
    
   private Checkpoint currentCheckpoint;

   // Checkpoints reached in this level (sound played, lantern lit), so walking back to an older
   // one stays silent. Saved as SaveData.activatedCheckpoints.
   private readonly HashSet<Checkpoint> heardCheckpoints = new HashSet<Checkpoint>();

   /// <summary>Raised when a new checkpoint becomes the respawn point (the save system autosaves here).</summary>
   public event Action<Checkpoint> CheckpointReached;

   /// <summary>
   /// Raised when the player is teleported back after dying, while the screen is still black
   /// (e.g. arrows still in flight remove themselves). Static, so listeners need no reference.
   /// </summary>
   public static event Action PlayerRespawned;

   // Static events survive Play mode with domain reload off: start each Play session empty.
   [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
   static void ResetStatics() => PlayerRespawned = null;

   /// <summary>The checkpoint the player respawns at; null = the level start.</summary>
   public Checkpoint CurrentCheckpoint => currentCheckpoint;
   [SerializeField] private Health health;
   [SerializeField] private PlayerMovement movement;
   [SerializeField] private float respawnDelay = 2f;
   [Tooltip("Seconds of no damage, counted from when the fade-in has finished. 0 turns it off completely.")]
   [SerializeField, Min(0f)] private float invulnerableSeconds = 5f;

   [Header("Fade")]
   [Tooltip("Seconds to fade to the colour. Happens at the END of the Respawn Delay, so the teleport still comes Respawn Delay after death.")]
   [SerializeField, Min(0f)] private float fadeOutDuration = 0.5f;
   [Tooltip("Seconds to fade back in after the teleport. The player can already move during it.")]
   [SerializeField, Min(0f)] private float fadeInDuration = 0.5f;
   [SerializeField] private Color fadeColor = Color.black;
   private ScreenFade screenFade;
   [Tooltip("Optional. Filled from the HeadLauncher on this GameObject if left empty.")]
   [SerializeField] private HeadController headController;
   [Tooltip("Optional. Filled from the HeadLauncher on this GameObject if left empty.")]
   [SerializeField] private ThirdPersonCamera cameraRig;
   private Vector3 startPosition;
   private Quaternion startRotation;
   private CharacterController characterController;

   void OnEnable()  => health.OnDied += RespawnPlayer;

   void OnDisable()
   {
       health.OnDied -= RespawnPlayer;

       // Disabling stops our coroutines; never leave the screen stuck half black.
       if (screenFade != null) screenFade.Clear();
   }

   void OnDestroy()
   {
       // The overlay has its own root object, so it isn't destroyed with the player.
       if (screenFade != null) Destroy(screenFade.gameObject);
   }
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

       // Built at runtime, so the fade needs no scene setup.
       screenFade = ScreenFade.Create(fadeColor);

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
          if (heardCheckpoints.Add(checkpoint))
          {
              GameSfx.Play(SfxId.Checkpoint, checkpoint.transform.position);
          }
          checkpoint.SetActivated(instant: false); // its lantern fades in (stays lit from now on)
          // Before the event: the autosave it triggers stores the updated activated list.
          CheckpointReached?.Invoke(checkpoint);
      }
    
      
   }
   
   void RespawnPlayer()
   {
       // OnDied fires only once per life (see Health.TakeDamage). A new death while a respawn
       // is still running can only happen during the fade-in (with invulnerableSeconds = 0):
       // start over instead of ignoring it, or the player would stay dead forever.
       // The new fade-out continues from the current darkness, so nothing flickers.
       // StopAllCoroutines (not StopCoroutine) also stops a fade nested inside the old
       // routine, which would otherwise keep running and fight the new one.
       // This script runs no other coroutines.
       StopAllCoroutines();
       StartCoroutine(RespawnRoutine());
   }

   IEnumerator RespawnRoutine()
   {
       // The fade-out takes the last part of the delay, so the teleport still happens
       // respawnDelay after death. A fade longer than the delay starts at the death itself.
       float fadeOut = Mathf.Min(fadeOutDuration, respawnDelay);
       yield return new WaitForSeconds(respawnDelay - fadeOut);

       // Read again each time, so a colour changed in the Inspector during Play mode applies.
       if (screenFade != null) screenFade.SetColor(fadeColor);
       yield return Fade(1f, fadeOut);

       // --- The screen is covered now: everything below is invisible to the player. ---
       Vector3 pos = currentCheckpoint ? currentCheckpoint.RespawnLocation.position : startPosition;
       Quaternion rot = currentCheckpoint ? currentCheckpoint.RespawnLocation.rotation : startRotation;
       Debug.unityLogger.Log($"Player Respawned {currentCheckpoint} pos : {pos} rot : {rot}");
       MoveTo(pos, rot);
       PlayerRespawned?.Invoke();

       // One more covered frame, so the reattached head, the snapped camera and the
       // CharacterController have all settled before anything becomes visible.
       yield return null;

       // Input comes back as the picture appears (Revive clears IsDead). The fade-in is added
       // to the invulnerability, so the player gets the full time AFTER it can see again.
       // 0 means off, so it isn't turned into "only during the fade-in".
       float invulnerable = invulnerableSeconds > 0f ? invulnerableSeconds + fadeInDuration : 0f;
       health.Revive(invulnerable);

       yield return Fade(0f, fadeInDuration);
   }

   /// <summary>
   /// Puts the player at a checkpoint right away and makes it the respawn point, without
   /// raising <see cref="CheckpointReached"/> (used after loading a save, while the loading
   /// screen covers everything). Null = the level start.
   /// </summary>
   public void PlaceAtCheckpoint(Checkpoint checkpoint)
   {
       currentCheckpoint = checkpoint;
       if (checkpoint != null)
       {
           RestoreActivated(checkpoint); // reached before the save: lit, no sound
       }
       Vector3 pos = checkpoint ? checkpoint.RespawnLocation.position : startPosition;
       Quaternion rot = checkpoint ? checkpoint.RespawnLocation.rotation : startRotation;
       MoveTo(pos, rot);
   }

   /// <summary>
   /// Ids of the checkpoints reached in this level (their lanterns are lit), for the save file.
   /// </summary>
   public List<string> ActivatedCheckpointIds()
   {
       var ids = new List<string>();
       foreach (Checkpoint checkpoint in heardCheckpoints)
       {
           if (checkpoint != null)
           {
               ids.Add(checkpoint.Id);
           }
       }
       return ids;
   }

   /// <summary>
   /// A checkpoint reached before the save (used when loading): its lantern is lit at once and
   /// reaching it again plays no sound. Doesn't change the respawn point.
   /// </summary>
   public void RestoreActivated(Checkpoint checkpoint)
   {
       if (checkpoint == null) return;
       heardCheckpoints.Add(checkpoint);
       checkpoint.SetActivated(instant: true);
   }

   /// <summary>Stops movement, reattaches the head, teleports and cuts the camera to the new spot.</summary>
   void MoveTo(Vector3 pos, Quaternion rot)
   {
       movement.ResetMovement();

       // A thrown head would stay where it landed. Put it back on the neck BEFORE the
       // teleport: as a child of the body it then moves along with it.
       if (headController != null) headController.Reattach();

       Teleport(pos, rot);

       // Cut the camera to the new spot, looking the way the respawn point faces. Without
       // this it would glide across the level and keep its old viewing direction.
       // The up/down angle goes back to the level start, so the player doesn't come back
       // staring at the floor or the ceiling. The screen is covered, so the reset is invisible.
       if (cameraRig != null) cameraRig.SnapToTarget(rot.eulerAngles.y, cameraRig.StartPitch);
   }

   /// <summary>Fades the overlay, or just waits the same time if it is missing.</summary>
   IEnumerator Fade(float targetAlpha, float duration)
   {
       if (screenFade != null)
       {
           yield return screenFade.FadeTo(targetAlpha, duration);
       }
       else if (duration > 0f)
       {
           // Keeps the timing the same: without an overlay the respawn simply has no fade.
           yield return new WaitForSeconds(duration);
       }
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
