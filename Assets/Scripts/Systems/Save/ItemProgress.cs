using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The item side of a save: crystals picked up (they don't come back), chests opened (they stay
/// open; empty once their item was taken), the held crystal and the current weapon. Lives on Systems.
///
/// - While playing it remembers pickups and chests (<see cref="MarkCollected"/>, <see cref="MarkChestOpened"/>,
///   <see cref="MarkChestEmptied"/>: an opened chest whose item wasn't taken gets the item back on load);
///   the held item and weapon are read from the player when saving.
/// - <see cref="SaveManager"/> decides what the next scene starts with: a loaded save, the state
///   carried into the next level, or nothing (new game). Any other scene load starts empty.
/// - <see cref="ApplyToScene"/> runs once the scene is ready (under the loading screen), after
///   PlayerItemsSetup gave the start weapon, so a saved weapon replaces the Sword.
///
/// Crystals placed in a scene have no ID of their own: it is scene + item + position (cm).
/// Chests use their chestId (with the scene).
/// </summary>
public class ItemProgress : MonoBehaviour
{
    public static ItemProgress Instance { get; private set; }

    /// <summary>One snapshot of the item state.</summary>
    public class State
    {
        public readonly HashSet<string> CollectedPickups = new HashSet<string>();
        public readonly HashSet<string> OpenedChests = new HashSet<string>();
        public readonly HashSet<string> EmptiedChests = new HashSet<string>();
        public string HeldItem = "";
        public string Weapon = "";
    }

    [Tooltip("All items a save can point to (weapons, crystals).")]
    [SerializeField] private ItemRegistry registry;
    [Tooltip("Tag of the player root.")]
    [SerializeField] private string playerTag = "Player";

    private State current = new State();
    private State pending;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        if (registry == null)
        {
            Debug.LogWarning("ItemProgress: no Item Registry assigned; held items and weapons won't be restored from saves.", this);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        current = pending ?? new State();
        pending = null;
    }

    // ------------------------------------------------------------ while playing

    /// <summary>A crystal from the scene was picked up: it won't come back after a load.</summary>
    public static void MarkCollected(ConsumableItem pickup)
    {
        if (Instance != null && pickup != null)
        {
            Instance.current.CollectedPickups.Add(PickupId(pickup));
        }
    }

    /// <summary>A chest was opened: it stays open after a load (with its item, until <see cref="MarkChestEmptied"/>).</summary>
    public static void MarkChestOpened(LootChest chest)
    {
        string id = ChestId(chest);
        if (Instance != null && id != null)
        {
            Instance.current.OpenedChests.Add(id);
        }
    }

    /// <summary>The item in an opened chest was taken: after a load the chest is open and empty.</summary>
    public static void MarkChestEmptied(LootChest chest)
    {
        string id = ChestId(chest);
        if (Instance != null && id != null)
        {
            Instance.current.EmptiedChests.Add(id);
        }
    }

    // ------------------------------------------------------------ save / load

    /// <summary>The scene loaded next starts with this state (applied in <see cref="ApplyToScene"/>).</summary>
    public void BeginLoad(State state)
    {
        pending = state ?? new State();
    }

    /// <summary>The current state, with the held item and weapon read from the player now.</summary>
    public State Capture()
    {
        var state = new State();
        state.CollectedPickups.UnionWith(current.CollectedPickups);
        state.OpenedChests.UnionWith(current.OpenedChests);
        state.EmptiedChests.UnionWith(current.EmptiedChests);
        state.HeldItem = current.HeldItem;
        state.Weapon = current.Weapon;

        GameObject player = GameObject.FindWithTag(playerTag);
        if (player != null)
        {
            ConsumableManager manager = player.GetComponentInChildren<ConsumableManager>();
            if (manager != null)
            {
                state.HeldItem = ItemRegistry.IdOf(manager.HeldItem);
            }
            PlayerWeapon weapon = player.GetComponentInChildren<PlayerWeapon>();
            if (weapon != null)
            {
                state.Weapon = ItemRegistry.IdOf(weapon.currentWeapon);
            }
        }
        WarnIfNotRegistered(state.HeldItem);
        WarnIfNotRegistered(state.Weapon);
        return state;
    }

    /// <summary>Writes the current state into a save.</summary>
    public void WriteTo(SaveData data)
    {
        State state = Capture();
        data.collectedPickups = new List<string>(state.CollectedPickups);
        data.openedChests = new List<string>(state.OpenedChests);
        data.emptiedChests = new List<string>(state.EmptiedChests);
        data.collectedPickups.Sort(System.StringComparer.Ordinal);
        data.openedChests.Sort(System.StringComparer.Ordinal);
        data.emptiedChests.Sort(System.StringComparer.Ordinal);
        data.heldItem = state.HeldItem;
        data.weapon = state.Weapon;
    }

    /// <summary>The item state stored in a save (old saves without it: nothing collected).</summary>
    public static State FromSave(SaveData data)
    {
        var state = new State();
        if (data.collectedPickups != null)
        {
            state.CollectedPickups.UnionWith(data.collectedPickups);
        }
        if (data.openedChests != null)
        {
            state.OpenedChests.UnionWith(data.openedChests);
        }
        if (data.emptiedChests != null)
        {
            state.EmptiedChests.UnionWith(data.emptiedChests);
        }
        state.HeldItem = data.heldItem ?? "";
        state.Weapon = data.weapon ?? "";
        return state;
    }

    /// <summary>
    /// Puts the state into the freshly loaded scene: removes collected crystals, opens chests,
    /// equips the weapon and gives the held crystal. Called by SaveManager once the scene is ready.
    /// </summary>
    public void ApplyToScene()
    {
        GameObject player = GameObject.FindWithTag(playerTag);
        Transform playerRoot = player != null ? player.transform : null;

        int removed = 0;
        foreach (ConsumableItem pickup in FindObjectsByType<ConsumableItem>())
        {
            // the crystal shown in the hand is a copy, never a scene pickup
            if (playerRoot != null && pickup.transform.IsChildOf(playerRoot))
            {
                continue;
            }
            if (current.CollectedPickups.Contains(PickupId(pickup)))
            {
                Destroy(pickup.gameObject);
                removed++;
            }
        }

        int opened = 0;
        foreach (LootChest chest in FindObjectsByType<LootChest>())
        {
            string id = ChestId(chest);
            if (id != null && current.OpenedChests.Contains(id) && !chest.IsOpened)
            {
                chest.LoadState(true, itemTaken: current.EmptiedChests.Contains(id));
                opened++;
            }
        }

        if (player != null)
        {
            ApplyWeapon(player);
            ApplyHeldItem(player);
        }

        Debug.Log($"ItemProgress: {removed} collected crystal(s) removed, {opened} chest(s) open, " +
            $"weapon '{current.Weapon}', held '{current.HeldItem}'.");
    }

    private void ApplyWeapon(GameObject player)
    {
        if (string.IsNullOrEmpty(current.Weapon))
        {
            return; // nothing saved: keep the start weapon
        }
        WeaponData weapon = registry != null ? registry.Find<WeaponData>(current.Weapon) : null;
        PlayerWeapon playerWeapon = player.GetComponentInChildren<PlayerWeapon>();
        if (weapon == null || playerWeapon == null)
        {
            Debug.LogWarning($"ItemProgress: can't restore weapon '{current.Weapon}' " +
                (weapon == null ? "(not in the Item Registry)." : "(player has no PlayerWeapon)."), this);
            return;
        }
        playerWeapon.Equip(weapon);
    }

    private void ApplyHeldItem(GameObject player)
    {
        if (string.IsNullOrEmpty(current.HeldItem))
        {
            return;
        }
        ConsumableData item = registry != null ? registry.Find<ConsumableData>(current.HeldItem) : null;
        ConsumableManager manager = player.GetComponentInChildren<ConsumableManager>();
        if (item == null || manager == null || !manager.TryPickUp(item))
        {
            Debug.LogWarning($"ItemProgress: can't restore held item '{current.HeldItem}' " +
                (item == null ? "(not in the Item Registry)." : "(no ConsumableManager, or already holding one)."), this);
        }
    }

    private void WarnIfNotRegistered(string id)
    {
        if (!string.IsNullOrEmpty(id) && registry != null && registry.Find<ItemData>(id) == null)
        {
            Debug.LogWarning($"ItemProgress: '{id}' is not in the Item Registry; a load can't restore it.", registry);
        }
    }

    // ------------------------------------------------------------ IDs

    /// <summary>"Test_Level|HealthCrystal|1250,50,-320": scene, item asset, position in cm.</summary>
    public static string PickupId(ConsumableItem pickup)
    {
        Vector3 p = pickup.transform.position;
        return pickup.gameObject.scene.name + "|" + ItemRegistry.IdOf(pickup.item) + "|" +
            Cm(p.x) + "," + Cm(p.y) + "," + Cm(p.z);
    }

    private static string Cm(float meters)
    {
        return Mathf.RoundToInt(meters * 100f).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>"Weapon_Test|837117d5-...": scene and chestId. Null without a chestId.</summary>
    private static string ChestId(LootChest chest)
    {
        if (chest == null || string.IsNullOrEmpty(chest.chestId))
        {
            return null;
        }
        return chest.gameObject.scene.name + "|" + chest.chestId;
    }
}
