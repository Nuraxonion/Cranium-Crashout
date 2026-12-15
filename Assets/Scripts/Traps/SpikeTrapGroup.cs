using System;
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
///
/// The Sequence list is the order (drag entries in the Inspector to change it). Each entry can
/// add an Extra Delay: that trap pops this much later than the pattern says, without shifting the
/// traps after it. Random ignores the order and the delays.
///
/// Wave + Group By Row: traps at the same distance along Row Direction (within Row Tolerance) form a
/// row and pop together, row after row, so a wave can sweep a whole hallway at once. The order in the
/// list doesn't matter then; it is taken from the positions.
/// </summary>
public class SpikeTrapGroup : MonoBehaviour
{
    [Serializable]
    public class Step
    {
        public SpikeTrap trap;

        [Tooltip("This trap pops this many seconds later than the pattern says. The others are not shifted.")]
        [Min(0f)] public float extraDelay;
    }

    [Tooltip("The traps in order (drag to reorder). Empty = every SpikeTrap under this object, in Hierarchy order, no extra delay.")]
    public List<Step> sequence = new List<Step>();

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

    [Header("Wave rows")]
    [Tooltip("Wave only: traps at the same distance along Row Direction pop together, row after row. The list order is ignored then.")]
    public bool groupByRow = false;

    [Tooltip("Direction the wave runs, in this object's local space (0,0,1 = its forward axis). Flip the sign to run it the other way.")]
    public Vector3 rowDirection = Vector3.forward;

    [Tooltip("Traps whose distance along Row Direction differs by less than this (m) are one row.")]
    [Min(0.01f)] public float rowTolerance = 1f;

    private readonly List<Step> steps = new List<Step>(); // the sequence in use, without empty entries
    private readonly List<List<Step>> waveSteps = new List<List<Step>>(); // Wave: what pops together, in order

    private void Awake()
    {
        foreach (Step step in sequence)
        {
            if (step != null && step.trap != null)
            {
                steps.Add(step);
            }
        }
        if (steps.Count == 0)
        {
            foreach (SpikeTrap trap in GetComponentsInChildren<SpikeTrap>())
            {
                steps.Add(new Step { trap = trap });
            }
        }

        // Awake runs before every Start, so the traps never start their own loop.
        foreach (Step step in steps)
        {
            step.trap.autoCycle = false;
        }
    }

    private void Start()
    {
        BuildWaveSteps();
        if (steps.Count > 0)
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
                    foreach (Step step in steps)
                    {
                        Fire(step);
                    }
                    break;

                case SpikePattern.Wave:
                    for (int i = 0; i < waveSteps.Count; i++)
                    {
                        foreach (Step step in waveSteps[reversed ? waveSteps.Count - 1 - i : i])
                        {
                            Fire(step);
                        }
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
                        for (int i = start; i < steps.Count; i += 2)
                        {
                            Fire(steps[i]);
                        }
                        yield return WaitUntilAllDown();
                    }
                    break;

                case SpikePattern.Random:
                    for (int i = 0; i < steps.Count; i++)
                    {
                        SpikeTrap trap = steps[UnityEngine.Random.Range(0, steps.Count)].trap;
                        if (trap != null)
                        {
                            trap.Trigger();
                        }
                        yield return new WaitForSeconds(stepDelay);
                    }
                    break;
            }

            yield return WaitUntilAllDown();
            yield return new WaitForSeconds(roundDelay);
        }
        while (loop);
    }

    // Wave: one trap per step in list order, or (Group By Row) the traps sorted along Row Direction and
    // bunched into rows. Built once: the traps don't move.
    private void BuildWaveSteps()
    {
        waveSteps.Clear();
        if (!groupByRow)
        {
            foreach (Step step in steps)
            {
                waveSteps.Add(new List<Step> { step });
            }
            return;
        }

        Vector3 direction = rowDirection.sqrMagnitude > 0.0001f ? rowDirection.normalized : Vector3.forward;
        var sorted = new List<Step>(steps);
        sorted.Sort((a, b) => Distance(a, direction).CompareTo(Distance(b, direction)));

        float rowStart = float.NegativeInfinity;
        foreach (Step step in sorted)
        {
            float d = Distance(step, direction);
            if (waveSteps.Count == 0 || d - rowStart > rowTolerance)
            {
                waveSteps.Add(new List<Step>());
                rowStart = d; // measured from the row's first trap, so rows can't creep together
            }
            waveSteps[waveSteps.Count - 1].Add(step);
        }
        Debug.Log($"SpikeTrapGroup '{name}': {steps.Count} traps in {waveSteps.Count} rows.", this);
    }

    // How far along the wave direction a trap sits, in this object's local space.
    private float Distance(Step step, Vector3 direction)
    {
        return Vector3.Dot(transform.InverseTransformPoint(step.trap.transform.position), direction);
    }

    private static void Fire(Step step)
    {
        if (step.trap != null)
        {
            step.trap.Trigger(step.extraDelay);
        }
    }

    private IEnumerator WaitUntilAllDown()
    {
        // One frame first; traps count as busy from Trigger on (also while waiting for their extra delay).
        yield return null;
        while (steps.Exists(s => s.trap != null && s.trap.IsBusy))
        {
            yield return null;
        }
    }
}
