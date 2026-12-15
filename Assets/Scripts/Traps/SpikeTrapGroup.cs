using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum SpikePattern
{
    AllTogether, // every trap pops at once
    Wave,        // one after another along the list: a path the player has to time
    Alternate,   // every second trap, then the others
    Random       // a random trap every Step Delay
}

/// <summary>
/// Plays several SpikeTraps as a pattern. The traps' own Auto Cycle is turned off,
/// so their timings (pop, stay, retract) still come from each trap, and the group
/// only decides when each one pops.
/// </summary>
public class SpikeTrapGroup : MonoBehaviour
{
    [Tooltip("The traps, in path order. Empty = every SpikeTrap under this object, in Hierarchy order.")]
    public List<SpikeTrap> traps = new List<SpikeTrap>();

    public SpikePattern pattern = SpikePattern.Wave;

    [Tooltip("Wave: time between one trap and the next. Random: time between pops.")]
    [Min(0f)] public float stepDelay = 0.3f;

    [Tooltip("Pause after a full round, before the next one.")]
    [Min(0f)] public float roundDelay = 1.5f;

    [Tooltip("Wait before the first round.")]
    [Min(0f)] public float startDelay = 0f;

    [Tooltip("Wave only: run back and forth instead of always starting at the first trap.")]
    public bool pingPong = false;

    [Tooltip("Repeat forever. Off = one round only.")]
    public bool loop = true;

    private void Awake()
    {
        if (traps.Count == 0)
        {
            traps.AddRange(GetComponentsInChildren<SpikeTrap>());
        }
        traps.RemoveAll(t => t == null);

        // Awake runs before every Start, so the traps never start their own loop.
        foreach (SpikeTrap trap in traps)
        {
            trap.autoCycle = false;
        }
    }

    private void Start()
    {
        if (traps.Count > 0)
        {
            StartCoroutine(Run());
        }
    }

    private IEnumerator Run()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        bool reversed = false;
        do
        {
            switch (pattern)
            {
                case SpikePattern.AllTogether:
                    foreach (SpikeTrap trap in traps)
                    {
                        trap.Trigger();
                    }
                    break;

                case SpikePattern.Wave:
                    for (int i = 0; i < traps.Count; i++)
                    {
                        traps[reversed ? traps.Count - 1 - i : i].Trigger();
                        yield return new WaitForSeconds(stepDelay);
                    }
                    if (pingPong)
                    {
                        reversed = !reversed;
                    }
                    break;

                case SpikePattern.Alternate:
                    for (int start = 0; start < 2; start++)
                    {
                        for (int i = start; i < traps.Count; i += 2)
                        {
                            traps[i].Trigger();
                        }
                        yield return WaitUntilAllDown();
                    }
                    break;

                case SpikePattern.Random:
                    for (int i = 0; i < traps.Count; i++)
                    {
                        traps[Random.Range(0, traps.Count)].Trigger();
                        yield return new WaitForSeconds(stepDelay);
                    }
                    break;
            }

            yield return WaitUntilAllDown();
            yield return new WaitForSeconds(roundDelay);
        }
        while (loop);
    }

    private IEnumerator WaitUntilAllDown()
    {
        // One frame first, so traps triggered this frame already count as busy.
        yield return null;
        while (traps.Exists(t => t != null && t.IsBusy))
        {
            yield return null;
        }
    }
}
