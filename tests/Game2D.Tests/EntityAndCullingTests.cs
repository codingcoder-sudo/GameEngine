using Physics2D;
using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>Test component: records update calls.</summary>
file sealed class CounterComponent : IComponent, IUpdatableComponent
{
    public int UpdateCount;
    public float LastDt;
    public Entity? LastOwner;

    public void Update(Entity owner, float dt)
    {
        UpdateCount++;
        LastDt = dt;
        LastOwner = owner;
    }
}

/// <summary>Marker component with no update behavior.</summary>
file sealed class MarkerComponent : IComponent
{
}

/// <summary>Removes a target entity from its scene on first update.</summary>
file sealed class RemoveSelfComponent : IComponent, IUpdatableComponent
{
    private readonly Scene _scene;
    private readonly Entity _target;
    public int UpdatedCount;

    public RemoveSelfComponent(Scene scene, Entity target)
    {
        _scene = scene;
        _target = target;
    }

    public void Update(Entity owner, float dt)
    {
        UpdatedCount++;
        _scene.RemoveEntity(_target);
    }
}

/// <summary>
/// Entities carry a transform plus typed components; scenes own entities and
/// drive component updates. Pure logic — no GL, no physics.
/// </summary>
public class EntityTests
{
    private sealed class TestScene : Scene { }

    [Fact]
    public void Entities_get_unique_ids()
    {
        var scene = new TestScene();
        var a = scene.AddEntity();
        var b = scene.AddEntity();
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void Entity_defaults()
    {
        var scene = new TestScene();
        var e = scene.AddEntity();
        Assert.Equal(Vec2.Zero, e.Position);
        Assert.Equal(0f, e.Rotation);
        Assert.Equal(new Vec2(1f, 1f), e.Scale);
        Assert.Same(scene, e.Scene);
    }

    [Fact]
    public void Components_add_get_has_remove()
    {
        var scene = new TestScene();
        var e = scene.AddEntity();

        var counter = new CounterComponent();
        var returned = e.AddComponent(counter);

        Assert.Same(counter, returned); // Add returns the component for chaining
        Assert.True(e.HasComponent<CounterComponent>());
        Assert.Same(counter, e.GetComponent<CounterComponent>());
        Assert.Null(e.GetComponent<MarkerComponent>());

        e.RemoveComponent<CounterComponent>();
        Assert.False(e.HasComponent<CounterComponent>());
        Assert.Null(e.GetComponent<CounterComponent>());
    }

    [Fact]
    public void Removing_a_missing_component_is_a_noop()
    {
        var scene = new TestScene();
        var e = scene.AddEntity();
        e.RemoveComponent<MarkerComponent>(); // must not throw
        Assert.False(e.HasComponent<MarkerComponent>());
    }

    [Fact]
    public void Scene_tracks_entities_and_removal()
    {
        var scene = new TestScene();
        var a = scene.AddEntity();
        var b = scene.AddEntity();
        Assert.Equal(2, scene.Entities.Count);

        scene.RemoveEntity(a);
        Assert.Equal(1, scene.Entities.Count);
        Assert.DoesNotContain(a, scene.Entities);
        Assert.Null(a.Scene);
        Assert.Same(scene, b.Scene);
    }

    [Fact]
    public void UpdateEntities_drives_updatable_components_in_order()
    {
        var scene = new TestScene();
        var e = scene.AddEntity();
        var counter = e.AddComponent(new CounterComponent());
        e.AddComponent(new MarkerComponent()); // no update behavior

        scene.UpdateEntities(1f / 60f);

        Assert.Equal(1, counter.UpdateCount);
        Assert.Equal(1f / 60f, counter.LastDt, 5);
        Assert.Same(e, counter.LastOwner);
    }

    [Fact]
    public void UpdateEntities_visits_every_entity()
    {
        var scene = new TestScene();
        var c1 = scene.AddEntity().AddComponent(new CounterComponent());
        var c2 = scene.AddEntity().AddComponent(new CounterComponent());

        scene.UpdateEntities(0.1f);

        Assert.Equal(1, c1.UpdateCount);
        Assert.Equal(1, c2.UpdateCount);
    }

    [Fact]
    public void An_entity_removed_during_update_is_not_visited_again()
    {
        var scene = new TestScene();
        var a = scene.AddEntity();
        var b = scene.AddEntity();

        // Component on 'a' removes 'b' when updated; snapshot iteration must
        // not crash and 'b' must not be updated after removal.
        var remover = a.AddComponent(new RemoveSelfComponent(scene, b));
        b.AddComponent(new CounterComponent());
        var bCounter = b.GetComponent<CounterComponent>()!;

        scene.UpdateEntities(0.016f);

        Assert.Equal(1, remover.UpdatedCount);
        Assert.Equal(0, bCounter.UpdateCount);
        Assert.DoesNotContain(b, scene.Entities);
        Assert.Contains(a, scene.Entities); // the remover's own entity stays
    }
}

/// <summary>
/// Tilemap culling: compute the visible tile range for a camera and enumerate
/// non-empty tiles inside it. Pure math over <see cref="TileMap"/> +
/// <see cref="Camera"/> — the M4c renderer consumes the result.
/// </summary>
public class TilemapCullingTests
{
    // 30x30 tiles of 1 m, origin (0,0); camera 1280x720 @ 32 px/m sees
    // 40 m x 22.5 m of world.
    private static (TileMap map, Camera cam) NewSetup()
    {
        var map = new TileMap(30, 30, 1f);
        var cam = new Camera { ViewportWidth = 1280, ViewportHeight = 720 };
        return (map, cam);
    }

    [Fact]
    public void Range_at_origin_clamps_to_the_map()
    {
        var (map, cam) = NewSetup();
        var range = TilemapCulling.GetVisibleRange(map, Vec2.Zero, cam);

        // World x [-20, 20], y [-11.25, 11.25] -> tiles clamped to the map.
        Assert.True(range.IsValid);
        Assert.Equal(0, range.MinX);
        Assert.Equal(0, range.MinY);
        Assert.Equal(20, range.MaxX);
        Assert.Equal(11, range.MaxY);
    }

    [Fact]
    public void Range_shifts_with_the_camera()
    {
        var (map, cam) = NewSetup();
        cam.Position = new Vec2(10f, 0f); // world x [-10, 30]
        var range = TilemapCulling.GetVisibleRange(map, Vec2.Zero, cam);

        Assert.Equal(0, range.MinX);
        Assert.Equal(29, range.MaxX); // clamped at Width - 1
    }

    [Fact]
    public void Range_honors_the_map_origin()
    {
        var (map, cam) = NewSetup();
        var origin = new Vec2(100f, 50f);
        cam.Position = new Vec2(100.5f, 50.5f); // world x [80.5, 120.5]
        var range = TilemapCulling.GetVisibleRange(map, origin, cam);

        // Tile x = floor((80.5 - 100)) = -20 -> clamped 0; max = floor(20.5) = 20.
        Assert.Equal(0, range.MinX);
        Assert.Equal(20, range.MaxX);
        Assert.Equal(0, range.MinY); // floor((50.5 - 11.25 - 50)) = floor(-10.75) -> clamped 0
    }

    [Fact]
    public void Range_is_invalid_when_fully_outside_the_map()
    {
        var (map, cam) = NewSetup();
        cam.Position = new Vec2(1000f, 0f); // far right of a 30 m map
        var range = TilemapCulling.GetVisibleRange(map, Vec2.Zero, cam);
        Assert.False(range.IsValid);
    }

    [Fact]
    public void Range_handles_negative_camera_positions()
    {
        var (map, cam) = NewSetup();
        cam.Position = new Vec2(-5f, 0f); // world x [-25, 15]
        var range = TilemapCulling.GetVisibleRange(map, Vec2.Zero, cam);

        Assert.True(range.IsValid);
        Assert.Equal(0, range.MinX); // clamped
        Assert.Equal(15, range.MaxX);
    }

    [Fact]
    public void VisibleTiles_enumerates_only_non_empty_tiles_in_range()
    {
        var (map, cam) = NewSetup();
        map.SetTile(0, 0, TileType.Solid);
        map.SetTile(5, 3, TileType.OneWay);
        map.SetTile(25, 25, TileType.Solid); // outside the visible range
        map.SetTile(1, 1, TileType.Empty);   // empty tiles never enumerate

        var tiles = TilemapCulling.VisibleTiles(map, Vec2.Zero, cam).ToList();

        Assert.Equal(2, tiles.Count);
        Assert.Contains(tiles, t => t.X == 0 && t.Y == 0 && t.Type == TileType.Solid);
        Assert.Contains(tiles, t => t.X == 5 && t.Y == 3 && t.Type == TileType.OneWay);
    }

    [Fact]
    public void VisibleTiles_is_empty_when_the_range_is_invalid()
    {
        var (map, cam) = NewSetup();
        map.SetTile(0, 0, TileType.Solid);
        cam.Position = new Vec2(1000f, 0f);

        Assert.Empty(TilemapCulling.VisibleTiles(map, Vec2.Zero, cam));
    }
}