namespace Physics2D;

/// <summary>
/// Motion type of a body.
/// </summary>
public enum BodyType
{
    /// <summary>Zero mass, never moves. Cannot be changed after creation in v1.</summary>
    Static,

    /// <summary>Fixed mass, simulated by forces and the solver.</summary>
    Dynamic,

    /// <summary>Zero mass, moved only by its velocity (platforms, elevators).</summary>
    Kinematic,
}