using UnityEngine;
using UnityEngine.SceneManagement;

public class MemoryLoader : MonoBehaviour
{
   private void OnTriggerEnter(Collider other)
   {
      if (other.tag == "Player")
      {
         SceneManager.LoadScene("Memory 1");
      }
   }
}
