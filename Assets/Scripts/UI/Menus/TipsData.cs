using UnityEngine;

/// <summary>
/// Gameplay tips shown on the loading screen, one at random per load. Edit the list in the
/// Inspector (Assets/ScriptableObject/UI/TipsData.asset).
/// </summary>
[CreateAssetMenu(fileName = "TipsData", menuName = "Scriptable Objects/UI/Tips Data")]
public class TipsData : ScriptableObject
{
    [SerializeField, TextArea(2, 4)] private string[] tips =
    {
        "Hold Aim and attack to throw your head. It can see what your body can't.",
        "Lost your head? Call it back with Respawn Head.",
        "Blocking only stops attacks from the front. Don't let them surround you.",
        "Enemies flash before they strike. That's your moment to block.",
        "Checkpoints catch you when you fall. Death sends you back to the last one.",
    };

    public int Count => tips != null ? tips.Length : 0;

    /// <summary>
    /// A random tip, never the same as <paramref name="previous"/> if there is more than one.
    /// Empty string if the list is empty.
    /// </summary>
    public string GetRandom(string previous = null)
    {
        if (Count == 0)
        {
            return string.Empty;
        }
        if (Count == 1)
        {
            return tips[0];
        }

        string tip;
        int guard = 0;
        do
        {
            tip = tips[Random.Range(0, tips.Length)];
        }
        while (tip == previous && ++guard < 16);
        return tip;
    }
}
