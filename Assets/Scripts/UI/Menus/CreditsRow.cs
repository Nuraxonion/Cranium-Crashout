using TMPro;
using UnityEngine;

/// <summary>One credits line: role (muted, left column) and name (right column).</summary>
public class CreditsRow : MonoBehaviour
{
    [SerializeField] private TMP_Text roleText;
    [SerializeField] private TMP_Text nameText;

    public void Set(string role, string personName)
    {
        if (roleText != null)
        {
            roleText.text = role;
        }
        if (nameText != null)
        {
            nameText.text = personName;
        }
    }
}
