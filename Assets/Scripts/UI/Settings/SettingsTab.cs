using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One page of the settings panel. Subclasses connect their rows to <see cref="SettingsManager"/>
/// in <see cref="Bind"/> and update them in <see cref="Refresh"/>, which runs whenever the
/// page is shown and whenever its category changes (e.g. after "Reset to defaults").
/// </summary>
public abstract class SettingsTab : MonoBehaviour
{
    [SerializeField] private SettingsCategory category;
    [Tooltip("Text on the tab button.")]
    [SerializeField] private string title = "Tab";
    [Tooltip("Row selected when the tab opens.")]
    [SerializeField] private Selectable firstSelected;
    [Tooltip("Lowest row. \"Up\" from the Reset/Back buttons goes here.")]
    [SerializeField] private Selectable lastSelected;

    private bool bound;

    public SettingsCategory Category => category;
    public string Title => title;
    public Selectable FirstSelected => firstSelected;

    /// <summary>The lowest row (the Reset/Back buttons' "up" target).</summary>
    public virtual Selectable BottomSelectable => lastSelected;

    protected virtual void OnEnable()
    {
        SettingsManager settings = SettingsManager.Instance;
        if (settings == null)
        {
            Debug.LogWarning($"{GetType().Name}: no SettingsManager (is the Systems prefab set up?).", this);
            return;
        }
        if (!bound)
        {
            bound = true;
            Bind(settings);
        }
        settings.CategoryChanged += OnCategoryChanged;
        Refresh();
    }

    protected virtual void OnDisable()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.CategoryChanged -= OnCategoryChanged;
        }
    }

    private void OnCategoryChanged(SettingsCategory changed)
    {
        if (changed == category)
        {
            Refresh();
        }
    }

    /// <summary>Connect every row to its setting. Called once, the first time the tab is shown.</summary>
    protected abstract void Bind(SettingsManager settings);

    /// <summary>Show the current values in every row.</summary>
    protected abstract void Refresh();
}
