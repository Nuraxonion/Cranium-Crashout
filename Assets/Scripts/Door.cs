using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the trigger zone object (Box Collider with "Is Trigger" ticked).
public class Door : MonoBehaviour
{
    [SerializeField] private Transform hinge;          // parent of the door mesh
    [SerializeField] private float openAngle = 90f;    // use -90 to swing the other way
    [SerializeField] private float duration = 1f;      // seconds to open or close

    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool playerInRange;
    private bool isOpen;
    private bool isMoving;

    private void Start()
    {
        closedRotation = hinge.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
    }

    private void Update()
    {
        if (playerInRange && !isMoving && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            StartCoroutine(MoveDoor());
    }

    private IEnumerator MoveDoor()
    {
        isMoving = true;
        isOpen = !isOpen;

        Quaternion from = hinge.localRotation;
        Quaternion to = isOpen ? openRotation : closedRotation;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            hinge.localRotation = Quaternion.Slerp(from, to, t / duration);
            yield return null;
        }

        hinge.localRotation = to;
        isMoving = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) playerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) playerInRange = false;
    }
}