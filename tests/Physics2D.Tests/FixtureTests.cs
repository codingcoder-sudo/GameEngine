using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

public class FixtureTests
{
    private static Body MakeBody(BodyType type = BodyType.Dynamic) => new(type);

    [Fact]
    public void FixtureDef_has_sensible_defaults()
    {
        var def = new FixtureDef();
        Assert.Equal(1f, def.Density, 5);
        Assert.Equal(0.5f, def.Friction, 5);
        Assert.Equal(0f, def.Restitution, 5);
        Assert.False(def.IsSensor);
        Assert.Null(def.UserData);
    }

    [Fact]
    public void CreateFixture_stores_shape_and_properties()
    {
        var body = MakeBody();
        var shape = BoxShape.Create(new Vec2(1, 1));
        var def = new FixtureDef { Density = 2f, Friction = 0.7f, Restitution = 0.3f, IsSensor = true };

        var fixture = body.CreateFixture(shape, def);

        Assert.Same(shape, fixture.Shape);
        Assert.Same(body, fixture.Body);
        Assert.Equal(2f, fixture.Density, 5);
        Assert.Equal(0.7f, fixture.Friction, 5);
        Assert.Equal(0.3f, fixture.Restitution, 5);
        Assert.True(fixture.IsSensor);
    }

    [Fact]
    public void CreateFixture_without_def_uses_defaults()
    {
        var body = MakeBody();
        var fixture = body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        Assert.Equal(1f, fixture.Density, 5);
        Assert.Equal(0.5f, fixture.Friction, 5);
        Assert.False(fixture.IsSensor);
    }

    [Fact]
    public void Fixture_mass_data_is_shape_mass_at_density()
    {
        var body = MakeBody();
        // box half extents (1,1) => area 4; density 2 => mass 8
        var fixture = body.CreateFixture(BoxShape.Create(new Vec2(1, 1)), new FixtureDef { Density = 2f });
        Assert.Equal(8f, fixture.MassData.Mass, 4);
    }

    [Fact]
    public void UserData_round_trips()
    {
        var body = MakeBody();
        object tag = "crate";
        var fixture = body.CreateFixture(BoxShape.Create(new Vec2(1, 1)), new FixtureDef { UserData = tag });
        Assert.Same(tag, fixture.UserData);
    }

    [Fact]
    public void Fixtures_are_listed_on_the_body()
    {
        var body = MakeBody();
        body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        body.CreateFixture(new CircleShape(0.5f));
        Assert.Equal(2, body.Fixtures.Count);
    }

    [Fact]
    public void IsOneWay_round_trips_through_fixture_def()
    {
        var body = MakeBody();
        var fixture = body.CreateFixture(BoxShape.Create(new Vec2(1, 1)),
            new FixtureDef { IsOneWay = true });
        Assert.True(fixture.IsOneWay);

        var normal = body.CreateFixture(BoxShape.Create(new Vec2(1, 1)));
        Assert.False(normal.IsOneWay);
    }
}