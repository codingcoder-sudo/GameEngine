using Physics2D.Math;
using Xunit;

namespace Game2D.Tests;

/// <summary>
/// Camera: world (meters, Y-up) <-> screen (pixels, Y-down) transforms with
/// zoom, optional pixel snapping, and smoothed follow. Pure math — no GL.
/// </summary>
public class CameraTests
{
    // 1280x720 viewport at default 32 px/m: center is (640, 360).
    private static Camera NewCamera() => new() { ViewportWidth = 1280, ViewportHeight = 720 };

    [Fact]
    public void Camera_center_maps_to_viewport_center()
    {
        var cam = NewCamera();
        Assert.Equal(new Vec2(640f, 360f), cam.WorldToScreen(cam.Position));
    }

    [Fact]
    public void World_x_right_is_screen_x_right()
    {
        var cam = NewCamera(); // at origin, 32 px/m
        var screen = cam.WorldToScreen(new Vec2(1f, 0f));
        Assert.Equal(640f + 32f, screen.X, 3); // 1 m right = 32 px right
        Assert.Equal(360f, screen.Y, 3);
    }

    [Fact]
    public void World_y_up_is_screen_y_up_i_e_decreasing_screen_y()
    {
        var cam = NewCamera();
        var screen = cam.WorldToScreen(new Vec2(0f, 1f));
        Assert.Equal(640f, screen.X, 3);
        Assert.Equal(360f - 32f, screen.Y, 3); // world up => screen up => smaller Y
    }

    [Fact]
    public void Zoom_multiplies_the_pixel_scale()
    {
        var cam = NewCamera();
        cam.Zoom = 2f;
        var screen = cam.WorldToScreen(new Vec2(1f, 0f));
        Assert.Equal(640f + 64f, screen.X, 3);
    }

    [Fact]
    public void ScreenToWorld_inverts_WorldToScreen()
    {
        var cam = NewCamera();
        cam.Position = new Vec2(12.5f, -3.25f);
        cam.Zoom = 1.5f;

        var world = new Vec2(7.125f, 4.5f);
        var back = cam.ScreenToWorld(cam.WorldToScreen(world));

        Assert.Equal(world.X, back.X, 3);
        Assert.Equal(world.Y, back.Y, 3);
    }

    [Fact]
    public void PixelSnap_rounds_screen_coordinates_to_integers()
    {
        var cam = NewCamera();
        var unsnapped = cam.WorldToScreen(new Vec2(0.0137f, -0.0291f));
        Assert.NotEqual(System.MathF.Round(unsnapped.X), unsnapped.X); // fractional without snap

        cam.PixelSnap = true;
        var snapped = cam.WorldToScreen(new Vec2(0.0137f, -0.0291f));
        Assert.Equal(System.MathF.Round(snapped.X), snapped.X);
        Assert.Equal(System.MathF.Round(snapped.Y), snapped.Y);
    }

    [Fact]
    public void Visible_world_size_follows_viewport_and_scale()
    {
        var cam = NewCamera(); // 1280x720 @ 32 px/m
        Assert.Equal(40f, cam.VisibleWorldSize.X, 3);  // 1280/32
        Assert.Equal(22.5f, cam.VisibleWorldSize.Y, 3); // 720/32

        cam.Zoom = 2f;
        Assert.Equal(20f, cam.VisibleWorldSize.X, 3);
    }

    [Fact]
    public void Follow_with_zero_smooth_time_snaps_instantly()
    {
        var cam = NewCamera();
        cam.Target = new Vec2(10f, 5f);
        cam.Update(1f / 60f);
        Assert.Equal(new Vec2(10f, 5f), cam.Position);
    }

    [Fact]
    public void Follow_approaches_the_target_without_overshooting()
    {
        var cam = NewCamera();
        cam.SmoothTime = 0.25f;
        cam.Target = new Vec2(100f, 0f);

        for (int i = 0; i < 600; i++) // 10 simulated seconds
        {
            cam.Update(1f / 60f);
            Assert.InRange(cam.Position.X, 0f, 100f); // never past the target
        }

        Assert.InRange(cam.Position.X, 99.9f, 100f); // converged
    }

    [Fact]
    public void Follow_with_no_target_is_a_noop()
    {
        var cam = NewCamera();
        cam.Update(1f);
        Assert.Equal(Vec2.Zero, cam.Position);
    }
}