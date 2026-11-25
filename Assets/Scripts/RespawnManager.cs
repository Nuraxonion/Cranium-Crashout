using UnityEngine;
using System.Collections;
public class RespawnManager : MonoBehaviour
{
    
   private Checkpoint currentCheckpoint;
   [SerializeField] private Health health;
   [SerializeField] private PlayerMovement movement;
   [SerializeField] private float respawnDelay = 2f;
   private bool respawning;
   
   
   private Vector3 startPosition;
   private Quaternion startRotation;
   void OnEnable()  => health.OnDied += RespawnPlayer;
   void OnDisable() => health.OnDied -= RespawnPlayer;
   void Awake()
   {
       // Fallback: respawn where the player started
       startPosition = transform.position;
       startRotation = transform.rotation;
   }
   public void setCheckPoint(Checkpoint checkpoint)
   {
      if (checkpoint == null) return;
      if (currentCheckpoint == null ||checkpoint.checkPointLevel >= currentCheckpoint.checkPointLevel)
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
       Vector3 pos = currentCheckpoint ? currentCheckpoint.respawnLocation.position : startPosition;
       Quaternion rot = currentCheckpoint ? currentCheckpoint.respawnLocation.rotation : startRotation;
       Debug.unityLogger.Log($"Player Respawned {currentCheckpoint} pos : {pos} rot : {rot}");
       transform.SetPositionAndRotation(pos, rot);
       health.Revive();

       respawning = false;
   }
   
   
}
