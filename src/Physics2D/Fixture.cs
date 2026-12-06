using Physics2D.Shapes;

namespace Physics2D;

/// <summary>
/// Parameters for <see cref="Body.CreateFixture"/>. All fields have sensible
/// defaults so the common case is just a shape.
/// </summary>
public struct FixtureDef
{
    public FixtureDef() { }

    /// <summary>Mass per square meter (2D density). Ignored for non-dynamic bodies.</summary>
    public float Density { get; set; } = 1f;

    /// <summary>Coulomb friction coefficient mixed with the other fixture (sqrt product).</summary>
    public float Friction { get; set; } = 0.5f;

    /// <summary>Bounciness mixed with the other fixture (max).</summary>
    public float Restitution { get; set; } = 0f;

    /// <summary>Sensors detect overlap but generate no contact forces.</summary>
    public bool IsSensor { get; set; }

    /// <summary>
    /// One-way platforms only block bodies falling onto them from above;
    /// bodies rising through or entering from the side pass through.
    /// Gated in World.UpdateContacts (contacts and sensor overlaps alike).
    /// </summary>
    public bool IsOneWay { get; set; }

    /// <summary>Collision filter category bits. Default: bit 0.</summary>
    public uint CategoryBits { get; set; } = 1;

    /// <summary>Collision filter mask: which categories this fixture collides with.</summary>
    public uint MaskBits { get; set; } = uint.MaxValue;

    /// <summary>Arbitrary user tag (e.g. an enum or game object reference).</summary>
    public object? UserData { get; set; }
}

/// <summary>
/// A collision shape attached to a body, plus material and filter properties.
/// In v1 fixtures sit at the body origin (no position offset); compound bodies
/// are built from multiple concentric fixtures.
/// </summary>
public class Fixture
{
    public Body Body { get; }
    public Shape Shape { get; }

    public float Density { get; internal set; }
    public float Friction { get; internal set; }
    public float Restitution { get; internal set; }
    public bool IsSensor { get; internal set; }
    public bool IsOneWay { get; internal set; }
    public uint CategoryBits { get; internal set; }
    public uint MaskBits { get; internal set; }
    public object? UserData { get; internal set; }

    /// <summary>Mass properties of this fixture at its density (zero for non-dynamic bodies).</summary>
    public MassData MassData { get; internal set; }

    internal Fixture(Body body, Shape shape, FixtureDef def)
    {
        Body = body;
        Shape = shape;
        Density = def.Density;
        Friction = def.Friction;
        Restitution = def.Restitution;
        IsSensor = def.IsSensor;
        IsOneWay = def.IsOneWay;
        CategoryBits = def.CategoryBits;
        MaskBits = def.MaskBits;
        UserData = def.UserData;

        MassData = body.Type == BodyType.Dynamic
            ? shape.ComputeMass(def.Density)
            : default;
    }

    /// <summary>True if this fixture can collide with <paramref name="other"/> via category/mask filtering.</summary>
    public bool ShouldCollide(Fixture other) =>
        (CategoryBits & other.MaskBits) != 0 && (other.CategoryBits & MaskBits) != 0;
}