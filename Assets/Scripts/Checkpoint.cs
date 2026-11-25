using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [SerializeField] public float checkPointLevel = 1f;
    [SerializeField] public Transform respawnLocation;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.tag == "Player")
        {
            RespawnManager manager = other.GetComponentInParent<RespawnManager>();
            manager.setCheckPoint(this);
        }
    }
}
