using Physics2D.Math;
using Physics2D.Shapes;
using Xunit;

namespace Physics2D.Tests;

/// <summary>
/// Tests for the in-memory tile grid and its construction API: validation,
/// FillRect, horizontal run merging into static box bodies, world placement
/// (row 0 at the bottom, Y-up), and grid edits not applying until rebuild.
/// Also covers end-to-end tilemap + world integration (landing on built rows).
/// </summary>
public class TileMapTests
{
    private static Body MakeBox(World world, Vec2 position, Vec2 halfExtents)
    {
        var body = world.CreateBody(BodyType.Dynamic);
        body.SetTransform(position, 0f);
        body.CreateFixture(BoxShape.Create(halfExtents));
        return body;
    }

    // --- Grid API ---

    [Fact]
    public void Constructor_rejects_invalid_dimensions_and_tile_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileMap(0, 4, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileMap(4, 0, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileMap(-1, 4, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileMap(4, 4, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileMap(4, 4, -0.5f));
    }

    [Fact]
    public void Width_Height_TileSize_round_trip()
    {
        var map = new TileMap(8, 6, 0.5f);
        Assert.Equal(8, map.Width);
        Assert.Equal(6, map.Height);
        Assert.Equal(0.5f, map.TileSize, 5);
    }

    [Fact]
    public void Grid_starts_all_empty()
    {
        var map = new TileMap(4, 4, 1f);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                Assert.Equal(TileType.Empty, map.GetTile(x, y));
    }

    [Fact]
    public void SetTile_GetTile_round_trip()
    {
        var map = new TileMap(4, 4, 1f);
        map.SetTile(1, 2, TileType.Solid);
        map.SetTile(3, 0, TileType.OneWay);
        Assert.Equal(TileType.Solid, map.GetTile(1, 2));
        Assert.Equal(TileType.OneWay, map.GetTile(3, 0));
        Assert.Equal(TileType.Empty, map.GetTile(1, 3));
    }

    [Fact]
    public void Out_of_range_tiles_throw()
    {
        var map = new TileMap(4, 4, 1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetTile(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.GetTile(0, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.SetTile(4, 0, TileType.Solid));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.SetTile(0, -1, TileType.Solid));
    }

    [Fact]
    public void FillRect_fills_inclusive_rectangle()
    {
        var map = new TileMap(6, 6, 1f);
        map.FillRect(1, 1, 3, 2, TileType.Solid);
        Assert.Equal(TileType.Solid, map.GetTile(1, 1));
        Assert.Equal(TileType.Solid, map.GetTile(3, 2));
        Assert.Equal(TileType.Empty, map.GetTile(0, 1));
        Assert.Equal(TileType.Empty, map.GetTile(4, 2));
        Assert.Equal(TileType.Empty, map.GetTile(1, 3));
    }

    [Fact]
    public void FillRect_out_of_range_throws()
    {
        var map = new TileMap(4, 4, 1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.FillRect(3, 3, 2, 1, TileType.Solid));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.FillRect(-1, 0, 2, 2, TileType.Solid));
    }

    // --- BuildBodies: run merging ---

    [Fact]
    public void BuildBodies_merges_horizontal_solid_runs_into_one_static_body()
    {
        var world = new World();
        var map = new TileMap(8, 4, 1f);
        for (int x = 0; x < 5; x++) map.SetTile(x, 1, TileType.Solid);

        var bodies = map.BuildBodies(world, new Vec2(0, 0));

        var run = Assert.Single(bodies);
        Assert.Equal(BodyType.Static, run.Type);
        Assert.Single(run.Fixtures);

        var box = Assert.IsType<BoxShape>(run.Fixtures[0].Shape);
        AssertVec.Equal(new Vec2(2.5f, 0.5f), box.HalfExtents);
        AssertVec.Equal(new Vec2(2.5f, 1.5f), run.Position); // center of a 5-wide run on row 1
        Assert.False(run.Fixtures[0].IsOneWay);
        Assert.Same(run, world.Bodies[0]);
    }

    [Fact]
    public void BuildBodies_splits_runs_on_type_change_and_gaps()
    {
        var world = new World();
        var map = new TileMap(8, 1, 1f);
        // Row 0: Solid x5, OneWay x1, empty x1, Solid x1 -> three runs.
        for (int x = 0; x < 5; x++) map.SetTile(x, 0, TileType.Solid);
        map.SetTile(5, 0, TileType.OneWay);
        map.SetTile(7, 0, TileType.Solid);

        var bodies = map.BuildBodies(world, new Vec2(0, 0));

        Assert.Equal(3, bodies.Count);

        var solid1 = Assert.IsType<BoxShape>(bodies[0].Fixtures[0].Shape);
        Assert.Equal(2.5f, solid1.HalfExtents.X, 4);
        Assert.Equal(2.5f, bodies[0].Position.X, 4);
        Assert.False(bodies[0].Fixtures[0].IsOneWay);

        Assert.True(bodies[1].Fixtures[0].IsOneWay);
        Assert.Equal(5.5f, bodies[1].Position.X, 4);

        var solid2 = Assert.IsType<BoxShape>(bodies[2].Fixtures[0].Shape);
        Assert.Equal(0.5f, solid2.HalfExtents.X, 4);
        Assert.Equal(7.5f, bodies[2].Position.X, 4);
        Assert.False(bodies[2].Fixtures[0].IsOneWay);
    }

    [Fact]
    public void BuildBodies_uses_origin_and_row_zero_at_bottom()
    {
        var world = new World();
        var map = new TileMap(2, 4, 2f); // 2 m tiles
        map.SetTile(0, 0, TileType.Solid); // bottom row
        map.SetTile(1, 3, TileType.Solid); // top row

        var bodies = map.BuildBodies(world, new Vec2(10, 20));

        Assert.Equal(2, bodies.Count);
        // Row 0 tile (0,0): center (10 + 0.5*2, 20 + 0.5*2) = (11, 21).
        // Row 3 tile (1,3): center (10 + 1.5*2, 20 + 3.5*2) = (13, 27).
        AssertVec.Equal(new Vec2(11, 21), bodies[0].Position);
        AssertVec.Equal(new Vec2(13, 27), bodies[1].Position);
    }

    [Fact]
    public void BuildBodies_empty_map_creates_no_bodies()
    {
        var world = new World();
        var map = new TileMap(4, 4, 1f);
        var bodies = map.BuildBodies(world, default);
        Assert.Empty(bodies);
        Assert.Empty(world.Bodies);
    }

    [Fact]
    public void BuildBodies_null_world_throws()
    {
        var map = new TileMap(2, 2, 1f);
        Assert.Throws<ArgumentNullException>(() => map.BuildBodies(null!, default));
    }

    [Fact]
    public void Rebuild_destroys_previous_bodies()
    {
        var world = new World();
        var map = new TileMap(4, 4, 1f);
        map.SetTile(0, 0, TileType.Solid);
        var first = map.BuildBodies(world, default);
        Assert.Single(world.Bodies);

        map.SetTile(1, 0, TileType.Solid); // extend the run
        var second = map.BuildBodies(world, default);

        Assert.DoesNotContain(first[0], world.Bodies);
        var only = Assert.Single(world.Bodies);
        var box = Assert.IsType<BoxShape>(only.Fixtures[0].Shape);
        Assert.Equal(1f, box.HalfExtents.X, 4); // now one 2-tile run
    }

    [Fact]
    public void Rebuild_can_move_the_map_to_a_new_origin()
    {
        var world = new World();
        var map = new TileMap(2, 2, 1f);
        map.FillRect(0, 0, 2, 1, TileType.Solid);
        map.BuildBodies(world, new Vec2(0, 0));

        map.BuildBodies(world, new Vec2(100, 50));

        var only = Assert.Single(world.Bodies);
        AssertVec.Equal(new Vec2(101, 50.5f), only.Position); // 2-tile run at new origin
    }

    [Fact]
    public void ClearBodies_removes_bodies_from_the_world()
    {
        var world = new World();
        var map = new TileMap(4, 4, 1f);
        map.SetTile(0, 0, TileType.Solid);
        map.BuildBodies(world, default);
        Assert.Single(world.Bodies);

        map.ClearBodies();

        Assert.Empty(world.Bodies);
    }

    [Fact]
    public void Grid_edits_do_not_change_bodies_until_rebuild()
    {
        var world = new World();
        var map = new TileMap(4, 4, 1f);
        map.SetTile(0, 0, TileType.Solid);
        map.BuildBodies(world, default);
        Assert.Single(world.Bodies);

        map.SetTile(2, 0, TileType.OneWay); // edit after build: no auto-rebuild
        Assert.Single(world.Bodies);

        map.BuildBodies(world, default);
        Assert.Equal(2, world.Bodies.Count); // now two separate runs
    }

    // --- Integration: built tilemap + world stepping ---

    [Fact]
    public void Body_lands_on_a_built_solid_row()
    {
        var world = new World { Gravity = new Vec2(0, -10f) };
        var map = new TileMap(10, 4, 1f);
        map.FillRect(0, 0, 10, 1, TileType.Solid); // ground row: top at y = 1
        map.BuildBodies(world, default);

        var box = MakeBox(world, new Vec2(5, 6), new Vec2(0.5f, 0.5f));
        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(1.5f, box.Position.Y, 1); // ground top (1.0) + half height (0.5)
        Assert.Equal(0f, box.LinearVelocity.Y, 1);
    }

    [Fact]
    public void Body_is_caught_by_a_built_one_way_row_from_above()
    {
        var world = new World { Gravity = new Vec2(0, -10f) };
        var map = new TileMap(10, 6, 1f);
        map.FillRect(0, 3, 10, 1, TileType.OneWay); // one-way row: y 3..4
        map.BuildBodies(world, default);

        var box = MakeBox(world, new Vec2(5, 8), new Vec2(0.5f, 0.5f));
        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(4.5f, box.Position.Y, 1); // rests on the one-way row top (4.0)
        Assert.Equal(0f, box.LinearVelocity.Y, 1);
    }

    [Fact]
    public void Body_jumping_up_passes_through_a_built_one_way_row()
    {
        var world = new World { Gravity = new Vec2(0, -10f) };
        var map = new TileMap(10, 6, 1f);
        map.FillRect(0, 3, 10, 1, TileType.OneWay); // platform y 3..4
        map.BuildBodies(world, default);

        var box = MakeBox(world, new Vec2(5, 1), new Vec2(0.5f, 0.5f)); // below the platform
        box.LinearVelocity = new Vec2(0, 12);

        int started = 0;
        world.ContactStarted += _ => started++;

        // Rise through the platform.
        for (int i = 0; i < 30 && box.Position.Y < 4.5f; i++) world.Step(world.FixedTimeStep);

        Assert.True(box.Position.Y > 4f, $"body should have passed through, Y={box.Position.Y}");
        Assert.Equal(0, started); // no contact while passing through from below

        // Fall back down and land on top.
        for (int i = 0; i < 240; i++) world.Step(world.FixedTimeStep);

        Assert.Equal(1, started); // caught exactly once, on landing
        Assert.Equal(4.5f, box.Position.Y, 1);
    }
}