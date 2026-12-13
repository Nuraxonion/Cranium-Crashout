using UnityEngine;

// A list of items with weights. A chest picks one of them.
// Create -> Cranium Crashout -> Loot Table
// Weights are relative: Sword 60, Axe 30, Rare Axe 10 = 60%, 30%, 10%.
[CreateAssetMenu(fileName = "NewLootTable", menuName = "Cranium Crashout/Loot Table")]
public class LootTable : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public ItemData item;
        public int weight = 10;
    }

    public Entry[] entries;
    public int emptyWeight = 0; // chance that the chest has nothing in it

    // Picks one item. Uses the random generator the chest gives it,
    // so the same chest always gets the same item.
    public ItemData Roll(System.Random rng)
    {
        if (entries == null)
        {
            return null;
        }

        // add up all weights
        int total = Mathf.Max(0, emptyWeight);
        foreach (Entry e in entries)
        {
            if (e != null && e.item != null && e.weight > 0)
            {
                total += e.weight;
            }
        }

        if (total <= 0)
        {
            return null;
        }

        // pick a number and see whose "slice" it lands in
        int roll = rng.Next(total);

        if (roll < emptyWeight)
        {
            return null; // empty chest
        }
        roll -= Mathf.Max(0, emptyWeight);

        foreach (Entry e in entries)
        {
            if (e == null || e.item == null || e.weight <= 0)
            {
                continue;
            }
            if (roll < e.weight)
            {
                return e.item;
            }
            roll -= e.weight;
        }

        return null;
    }
}
