namespace Game2D;

/// <summary>Marker interface for components attached to an <see cref="Entity"/>.</summary>
public interface IComponent
{
}

/// <summary>
/// Component that receives fixed-timestep updates from its scene. Implement
/// alongside <see cref="IComponent"/>.
/// </summary>
public interface IUpdatableComponent : IComponent
{
    /// <summary>Called once per fixed step while the owner is in a scene.</summary>
    void Update(Entity owner, float dt);
}