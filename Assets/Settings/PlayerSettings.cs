using UnityEngine;

[CreateAssetMenu(fileName = "PlayerSettings", menuName = "Scriptable Objects/PlayerSettings")]
public class PlayerSettings : ScriptableObject
{
    public Vector2 lookSensitivity = new Vector2(20f, 20f);
    public bool invertX;
    public bool invertY;
}
