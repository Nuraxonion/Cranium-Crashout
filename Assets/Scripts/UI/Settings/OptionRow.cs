using System;
using UnityEngine;

/// <summary>
/// Connects an <see cref="OptionSelector"/> row to one setting (a choice or on/off).
/// Bound in code by the tab (see <see cref="SettingsTab"/>).
/// </summary>
[RequireComponent(typeof(OptionSelector))]
public class OptionRow : MonoBehaviour
{
    private static readonly string[] OffOn = { "Off", "On" };

    private OptionSelector selector;
    private Func<int> getter;
    private Action<int> setter;

    public void Bind(string[] options, Func<int> get, Action<int> set)
    {
        if (selector == null)
        {
            selector = GetComponent<OptionSelector>();
            selector.ValueChanged += OnChanged;
        }
        getter = get;
        setter = set;
        selector.SetOptions(options);
        Refresh();
    }

    /// <summary>On/off setting shown as "Off" / "On".</summary>
    public void BindBool(Func<bool> get, Action<bool> set)
    {
        Bind(OffOn, () => get() ? 1 : 0, i => set(i == 1));
    }

    /// <summary>Enum setting; the option texts are in the enum's order.</summary>
    public void BindEnum<T>(string[] options, Func<T> get, Action<T> set) where T : Enum
    {
        Bind(options, () => Convert.ToInt32(get()), i => set((T)Enum.ToObject(typeof(T), i)));
    }

    /// <summary>Shows the setting's current value without raising a change.</summary>
    public void Refresh()
    {
        if (selector != null && getter != null)
        {
            selector.SetIndexWithoutNotify(getter());
        }
    }

    private void OnChanged(int index)
    {
        setter?.Invoke(index);
    }

    private void OnDestroy()
    {
        if (selector != null)
        {
            selector.ValueChanged -= OnChanged;
        }
    }
}
