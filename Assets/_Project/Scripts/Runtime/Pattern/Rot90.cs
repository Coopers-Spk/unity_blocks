/// <summary>
/// Quarter-turn rotation about the Y axis. Duplo bricks snap to the stud grid,
/// so no other angle is physically placeable — this is deliberately not a Quaternion.
/// </summary>
public enum Rot90
{
    Deg0 = 0,
    Deg90 = 1,
    Deg180 = 2,
    Deg270 = 3
}
