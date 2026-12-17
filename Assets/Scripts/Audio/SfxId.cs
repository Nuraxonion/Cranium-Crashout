/// <summary>
/// The gameplay sound effects. Each one has an entry in the SfxLibrary asset
/// (Assets/Resources/SfxLibrary.asset), where its clip, volume and pitch are set.
/// Add new values at the end, so the entries already set up keep their id.
/// </summary>
public enum SfxId
{
    Attack,      // player swing (every combo step)
    Block,       // player blocked an enemy hit
    Checkpoint,  // a new checkpoint was reached
    Crystal,     // a buff crystal was used (not on pickup)
    Door,        // a door opens or closes, and the fake door bites
    EnemyDeath,  // any enemy dies
    Spikes,      // a spike trap pops out
    EnemySwing,  // the Swordsman's melee swing
    Footstep,    // player walking (looped while moving, see PlayerFootsteps)
    PressurePlate // a pressure plate gets pressed
}
