using System.Threading;
using Physics2D.Math;

namespace Game2D;

/// <summary>
/// A game object: an id, a transform, and typed <see cref="IComponent"/>s.
/// Scenes own entities (<see cref="Scene.AddEntity"/>) and drive component
/// updates; entities themselves hold no behavior.
/// </summary>
public sealed class Entity
{
    private static int _nextId;

    private readonly List<IComponent> _components = new();
    private readonly Dictionary<Type, IComponent> _byType = new();

    /// <summary>Process-unique id (assigned on construction).</summary>
    public int Id { get; } = Interlocked.Increment(ref _nextId);

    /// <summary>World position in meters.</summary>
    public Vec2 Position { get; set; }

    /// <summary>Rotation in radians.</summary>
    public float Rotation { get; set; }

    /// <summary>Uniform-ish scale multiplier (1 = sprite native size).</summary>
    public Vec2 Scale { get; set; } = new(1f, 1f);

    /// <summary>The scene that owns this entity; null once removed.</summary>
    public Scene? Scene { get; internal set; }

    /// <summary>Attach a component. Returns the component for chaining.</summary>
    public T AddComponent<T>(T component) where T : IComponent
    {
        if (component is null) throw new ArgumentNullException(nameof(component));
        var type = typeof(T);
        _byType[type] = component;
        _components.Add(component);
        return component;
    }

    /// <summary>True when a component of type <typeparamref name="T"/> is attached.</summary>
    public bool HasComponent<T>() where T : IComponent => _byType.ContainsKey(typeof(T));

    /// <summary>The attached component of type <typeparamref name="T"/>, or null.</summary>
    public T? GetComponent<T>() where T : IComponent =>
        _byType.TryGetValue(typeof(T), out var c) ? (T?)c : default;

    /// <summary>Detach the component of type <typeparamref name="T"/>; no-op when absent.</summary>
    public void RemoveComponent<T>() where T : IComponent
    {
        if (_byType.Remove(typeof(T), out var component))
            _components.Remove(component);
    }

    /// <summary>Snapshot of attached components in insertion order (scene update uses this).</summary>
    internal List<IComponent> GetComponentSnapshot() => new(_components);
}