using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

public class BodyTests
{
    private static Body MakeDynamic() => new(BodyType.Dynamic);

    [Fact]
    public void Dynamic_body_mass_comes_from_its_fixtures()
    {
        // square side 2, density 1 => mass 4, inertia m(w^2+h^2)/12 = 8/3
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));

        Assert.Equal(4f, body.Mass, 4);
        Assert.Equal(8f / 3f, body.Inertia, 4);
        Assert.Equal(0.25f, body.InvMass, 4);
        Assert.Equal(3f / 8f, body.InvInertia, 4);
    }

    [Fact]
    public void Multiple_fixtures_sum_their_mass()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));

        Assert.Equal(8f, body.Mass, 4);
        Assert.Equal(16f / 3f, body.Inertia, 4);
        Assert.Equal(0.125f, body.InvMass, 4);
    }

    [Fact]
    public void Static_body_has_no_mass()
    {
        var body = new Body(BodyType.Static);
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        Assert.Equal(0f, body.Mass, 5);
        Assert.Equal(0f, body.InvMass, 5);
        Assert.Equal(0f, body.InvInertia, 5);
    }

    [Fact]
    public void Kinematic_body_has_no_mass()
    {
        var body = new Body(BodyType.Kinematic);
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        Assert.Equal(0f, body.InvMass, 5);
        Assert.Equal(0f, body.InvInertia, 5);
    }

    [Fact]
    public void FixedRotation_removes_angular_inertia()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        body.FixedRotation = true;

        Assert.Equal(0f, body.InvInertia, 5);
        Assert.Equal(0.25f, body.InvMass, 4); // linear mass unchanged
    }

    [Fact]
    public void ApplyForce_accumulates()
    {
        var body = MakeDynamic();
        body.ApplyForce(new Vec2(10, 0));
        body.ApplyForce(new Vec2(0, 5));
        AssertVec.Equal(new Vec2(10, 5), body.Force);
    }

    [Fact]
    public void ApplyForceAtPoint_adds_torque()
    {
        var body = MakeDynamic();
        // force (1,0) applied at (0,1) relative to body at origin:
        // torque = cross(point - position, force) = 0*0 - 1*1 = -1
        body.ApplyForceAtPoint(new Vec2(1, 0), new Vec2(0, 1));
        Assert.Equal(-1f, body.Torque, 4);
    }

    [Fact]
    public void ApplyLinearImpulse_changes_velocity_by_impulse_over_mass()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1))); // mass 4
        body.ApplyLinearImpulse(new Vec2(4, 0));
        AssertVec.Equal(new Vec2(1, 0), body.LinearVelocity);
    }

    [Fact]
    public void ApplyAngularImpulse_changes_angular_velocity()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1))); // invInertia 3/8
        body.ApplyAngularImpulse(8f / 3f);
        Assert.Equal(1f, body.AngularVelocity, 4);
    }

    [Fact]
    public void SetTransform_updates_position_and_world_aabb()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        body.SetTransform(new Vec2(5, 5), 0f);

        AssertVec.Equal(new Vec2(5, 5), body.Position);
        var aabb = body.WorldAabb;
        AssertVec.Equal(new Vec2(4, 4), aabb.Min);
        AssertVec.Equal(new Vec2(6, 6), aabb.Max);
    }

    [Fact]
    public void WorldAabb_of_rotated_box_is_the_diamond_bound()
    {
        var body = MakeDynamic();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        body.SetTransform(Vec2.Zero, MathF.PI / 4);

        float d = MathF.Sqrt(2f);
        var aabb = body.WorldAabb;
        Assert.Equal(-d, aabb.Min.X, 3);
        Assert.Equal(-d, aabb.Min.Y, 3);
        Assert.Equal(d, aabb.Max.X, 3);
        Assert.Equal(d, aabb.Max.Y, 3);
    }

    [Fact]
    public void Adding_a_fixture_recomputes_mass()
    {
        var body = MakeDynamic();
        Assert.Equal(0f, body.Mass, 5);
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        Assert.Equal(4f, body.Mass, 4);
    }
}