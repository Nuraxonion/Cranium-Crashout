using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives the player in every level what crystals, chests and weapon pickups need, at runtime,
/// so no scene has to be edited. Lives on Systems (survives scene changes).
///
/// Only adds what is missing, so a scene that already has it (Test_Level's crystal setup,
/// Weapon_Test's PlayerWeapon) keeps its own and never gets a second trigger:
/// - PlayerWeapon and PlayerBuffs on the player root (with the start weapon if the scene gives none)
/// - ConsumableManager on Body, with an "Item hold point" child
/// - a "ConsumablePickupTrigger" child on Body (trigger capsule + ConsumablePickup)
/// - HeadKnockoff on the player root (head comes off after a lot of damage in a short time), with the values below
/// - the animated body (Resources/PlayerBodyRig.prefab) under Body; the old static body mesh is hidden, not deleted
/// - ShadowLightManager on the player root: only the lights closest to the camera cast shadows (values below)
/// </summary>
public class PlayerItemsSetup : MonoBehaviour
{
    private const float FindInterval = 0.5f;
    private const string HoldPointName = "Item hold point";
    private const string TriggerName = "ConsumablePickupTrigger";
    private const string BodyRigResource = "PlayerBodyRig"; // Assets/Resources/PlayerBodyRig.prefab

    [Tooltip("Tag of the player root.")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Child of the player root that gets the crystal parts (the root if there is none).")]
    [SerializeField] private string bodyName = "Body";

    [Header("Crystal pickup trigger (same as in Test_Level)")]
    [SerializeField] private float triggerRadius = 0.66f;
    [SerializeField] private float triggerHeight = 2.93f;

    [Header("Weapons")]
    [Tooltip("Add PlayerWeapon if the player has none, so chests and weapon pickups work.")]
    [SerializeField] private bool addPlayerWeapon = true;
    [Tooltip("Weapon the player starts with when the scene gives none (a PlayerWeapon added here, or one with Current Weapon empty). A weapon set in the scene is kept. Empty = start without a weapon.")]
    [SerializeField] private WeaponData startWeapon;

    [Header("Head knock-off")]
    [Tooltip("Add HeadKnockoff to the player if it has none: the head is knocked off when the player takes a lot of damage in a short time.")]
    [SerializeField] private bool addHeadKnockoff = true;
    [Tooltip("Values for the head knock-off. Applied live, also while playing.")]
    [SerializeField] private HeadKnockoffSettings headKnockoff = new HeadKnockoffSettings();

    [Header("Animated body")]
    [Tooltip("Put the animated body (Assets/Resources/PlayerBodyRig.prefab) under Body and hide the old static body mesh. Its alignment is set on that prefab, once for all levels.")]
    [SerializeField] private bool addAnimatedBody = true;

    [Header("Shadowed lights")]
    [Tooltip("Add ShadowLightManager to the player: only the lights closest to the camera cast shadows (fits URP's shadow atlas). Applied live, also while playing.")]
    [SerializeField] private ShadowLightSettings shadowLights = new ShadowLightSettings();

    private GameObject setUpPlayer;
    private float nextFindTime;
    private bool warnedMissingRig;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        setUpPlayer = null;
        nextFindTime = 0f;
        TrySetup();
    }

    private void Update()
    {
        // Menus have no player; keep looking now and then (cheap), in case one appears later.
        if (setUpPlayer == null && Time.unscaledTime >= nextFindTime)
        {
            TrySetup();
        }
    }

    private void TrySetup()
    {
        nextFindTime = Time.unscaledTime + FindInterval;

        GameObject player = GameObject.FindWithTag(playerTag);
        if (player == null)
        {
            return;
        }
        setUpPlayer = player;

        if (player.GetComponent<PlayerBuffs>() == null)
        {
            player.AddComponent<PlayerBuffs>();
        }

        // A HeadKnockoff the scene already has keeps its own values.
        if (addHeadKnockoff && player.GetComponent<HeadKnockoff>() == null && player.GetComponent<Health>() != null)
        {
            player.AddComponent<HeadKnockoff>().Settings = headKnockoff;
        }

        if (player.GetComponent<ShadowLightManager>() == null)
        {
            player.AddComponent<ShadowLightManager>().Settings = shadowLights;
        }

        PlayerWeapon weapon = player.GetComponentInChildren<PlayerWeapon>(true);
        if (weapon == null && addPlayerWeapon)
        {
            weapon = player.AddComponent<PlayerWeapon>();
        }
        // Only when the player has no weapon yet; a weapon the scene sets (Weapon_Test) stays.
        // Step 7: a loaded save will equip its saved weapon after this, so the save wins.
        if (weapon != null && weapon.currentWeapon == null && startWeapon != null)
        {
            weapon.Equip(startWeapon);
        }

        Transform body = player.transform.Find(bodyName);
        if (body == null)
        {
            body = player.transform;
        }

        ConsumableManager manager = player.GetComponentInChildren<ConsumableManager>(true);
        if (manager == null)
        {
            manager = body.gameObject.AddComponent<ConsumableManager>();
        }
        if (manager.holdPoint == null)
        {
            manager.holdPoint = CreateChild(manager.transform, HoldPointName).transform;
        }

        if (player.GetComponentInChildren<ConsumablePickup>(true) == null)
        {
            // ConsumablePickup brings its CapsuleCollider (RequireComponent) and finds the manager in its parents.
            GameObject trigger = CreateChild(manager.transform, TriggerName);
            ConsumablePickup pickup = trigger.AddComponent<ConsumablePickup>();
            CapsuleCollider capsule = pickup.GetComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.radius = triggerRadius;
            capsule.height = triggerHeight;
            capsule.direction = 1;
            capsule.center = Vector3.zero;
        }

        // Last, so the rig's PlayerAnimator finds the ConsumableManager added above.
        if (addAnimatedBody && body != player.transform)
        {
            AttachBodyRig(body);
        }
    }

    private void AttachBodyRig(Transform body)
    {
        if (body.GetComponentInChildren<PlayerAnimator>(true) != null)
        {
            return; // already there (this scene, or a scene that has its own)
        }

        GameObject prefab = Resources.Load<GameObject>(BodyRigResource);
        if (prefab == null)
        {
            if (!warnedMissingRig)
            {
                warnedMissingRig = true;
                Debug.LogWarning("PlayerItemsSetup: no Resources/" + BodyRigResource + ".prefab. Run Tools > Cranium Crashout > Setup Player Animation. The player keeps the static body.");
            }
            return;
        }

        // Keeps the prefab's local position, rotation and scale: the alignment for every level.
        GameObject rig = Instantiate(prefab, body, false);
        rig.name = prefab.name;

        MeshRenderer oldBody = body.GetComponent<MeshRenderer>();
        if (oldBody != null)
        {
            PlayerAnimator driver = rig.GetComponent<PlayerAnimator>();
            if (driver != null)
            {
                driver.UseBodyMaterial(oldBody);
            }
            oldBody.enabled = false; // hidden, not deleted: the scene stays as it is
        }
    }

    private static GameObject CreateChild(Transform parent, string childName)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        return child;
    }
}
