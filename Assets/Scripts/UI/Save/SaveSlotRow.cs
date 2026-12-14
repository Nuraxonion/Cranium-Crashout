using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One row of the Load Game list: picture, name, level / playtime / date and the slot number.
/// Empty slots are shown greyed out and can't be selected. Filled in by <see cref="LoadGameMenu"/>.
/// </summary>
[RequireComponent(typeof(Button))]
public class SaveSlotRow : MonoBehaviour, ISelectHandler
{
    [SerializeField] private RawImage picture;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text detailsText;
    [SerializeField] private TMP_Text slotText;

    [Header("Colors")]
    [SerializeField] private Color titleColor = new Color(0.9f, 0.86f, 0.78f, 1f);
    [SerializeField] private Color mutedColor = new Color(0.6f, 0.57f, 0.52f, 1f);
    [SerializeField] private Color noPictureColor = new Color(0.16f, 0.15f, 0.13f, 1f);

    private Button button;
    private Texture2D texture;
    private LoadGameMenu owner;

    public int Slot { get; private set; }

    /// <summary>The save in this slot; null if the slot is empty or damaged.</summary>
    public SaveData Data { get; private set; }

    public bool IsDamaged { get; private set; }

    public bool IsEmpty => Data == null && !IsDamaged;

    public Button Button => button != null ? button : button = GetComponent<Button>();

    public void Init(LoadGameMenu menu, int slot)
    {
        owner = menu;
        Slot = slot;
        Button.onClick.AddListener(() =>
        {
            UISounds.PlaySubmit();
            owner.OnRowClicked(this);
        });
    }

    /// <summary>Shows a slot's content. <paramref name="data"/> null + not damaged = empty slot.</summary>
    public void Show(SaveData data, bool damaged)
    {
        Data = data;
        IsDamaged = data == null && damaged;
        ClearTexture();

        if (slotText != null)
        {
            slotText.text = Slot.ToString("00");
        }

        if (Data != null)
        {
            SetTexts(Data.DisplayTitle, titleColor, Details(Data));
            texture = SaveFileStore.LoadScreenshot(Slot);
        }
        else if (IsDamaged)
        {
            SetTexts("Damaged save", titleColor, "This file can't be read. It can only be deleted.");
        }
        else
        {
            SetTexts("Empty slot", mutedColor, "");
        }

        if (picture != null)
        {
            picture.texture = texture;
            picture.color = texture != null ? Color.white : noPictureColor;
        }
        Button.interactable = !IsEmpty;
    }

    /// <summary>"Level 1   ·   0:12:34   ·   09.12.2026 14:02".</summary>
    public static string Details(SaveData data)
    {
        return SceneNames.DisplayName(data.scene) + "   ·   " + SaveData.FormatPlaytime(data.playtimeSeconds) +
            "   ·   " + SaveData.FormatDate(data.SavedAtLocal);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!UISelection.IsSilent)
        {
            UISounds.PlayNavigate();
        }
        if (owner != null)
        {
            owner.ScrollTo((RectTransform)transform);
        }
    }

    private void SetTexts(string title, Color color, string details)
    {
        if (titleText != null)
        {
            titleText.text = title;
            titleText.color = color;
        }
        if (detailsText != null)
        {
            detailsText.text = details;
        }
    }

    private void ClearTexture()
    {
        if (texture != null)
        {
            Destroy(texture);
            texture = null;
        }
        if (picture != null)
        {
            picture.texture = null;
        }
    }

    private void OnDestroy()
    {
        ClearTexture();
    }
}
