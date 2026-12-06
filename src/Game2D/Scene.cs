namespace Game2D;

/// <summary>
/// A stack-managed game state (title screen, level, pause menu, ...). The
/// engine calls <see cref="Update"/> a variable number of times per frame at
/// the fixed timestep, then <see cref="Draw"/> exactly once per frame. Only
/// the top scene of the engine's stack is driven; lower scenes stay frozen
/// (they keep their state, e.g. for pause overlays).
/// <para>
/// Scenes also own <see cref="Entity"/> objects: <see cref="AddEntity"/>
/// creates one, <see cref="UpdateEntities"/> drives every attached
/// <see cref="IUpdatableComponent"/> each fixed step.
/// </para>
/// </summary>
public abstract class Scene
{
    private readonly List<Entity> _entities = new();

    /// <summary>The engine that owns this scene, set when pushed. Null while popped.</summary>
    public Game2DEngine? Engine { get; internal set; }

    /// <summary>Entities currently owned by this scene, in creation order.</summary>
    public IReadOnlyList<Entity> Entities => _entities;

    /// <summary>Called once when the scene becomes the top of the stack.</summary>
    public virtual void OnEnter() { }

    /// <summary>Called once when the scene is popped or replaced.</summary>
    public virtual void OnExit() { }

    /// <summary>Fixed-timestep simulation tick. Runs 0..n times per frame; <paramref name="dt"/> is always <see cref="TimeService.FixedDeltaTime"/>.</summary>
    public virtual void Update(float dt) { }

    /// <summary>Draw phase, once per frame at the display's variable rate.</summary>
    public virtual void Draw() { }

    /// <summary>Create an entity owned by this scene.</summary>
    public Entity AddEntity()
    {
        var entity = new Entity { Scene = this };
        _entities.Add(entity);
        return entity;
    }

    /// <summary>Remove an entity (nulls its <see cref="Entity.Scene"/>). No-op when not owned.</summary>
    public void RemoveEntity(Entity entity)
    {
        if (entity is null) return;
        if (_entities.Remove(entity))
            entity.Scene = null;
    }

    /// <summary>
    /// Drive <see cref="IUpdatableComponent"/> on every entity, in creation
    /// order. Entities removed mid-pass are skipped (snapshot iteration);
    /// components removed mid-pass are not revisited.
    /// </summary>
    public void UpdateEntities(float dt)
    {
        var entitySnapshot = new List<Entity>(_entities);
        foreach (var entity in entitySnapshot)
        {
            if (entity.Scene != this) continue; // removed during this pass

            var componentSnapshot = entity.GetComponentSnapshot();
            for (int i = 0; i < componentSnapshot.Count; i++)
            {
                if (componentSnapshot[i] is IUpdatableComponent updatable)
                    updatable.Update(entity, dt);
            }
        }
    }
}