using System.Numerics;
using HomeBuilder.Rendering;

namespace HomeBuilder.Rendering.IntegrationTests;

public class DepthRasterizerTests
{
    [Fact]
    public void RasterOutputIsIndependentOfFaceOrder()
    {
        SceneFace[] overlap =
        [
            new([new(0, 0, 0), new(1000, 0, 0), new(1000, 1000, 0), new(0, 1000, 0)], "#FF0000"),
            new(
                [new(200, 200, 500), new(800, 200, 500), new(800, 800, 500), new(200, 800, 500)],
                "#00FF00"
            ),
        ];
        var front = new SceneProjection(overlap);
        front.Update(0, 1.55f, 256, 256, 1600, Vector2.Zero, false);
        var rasterA = new DepthRasterizer(256, 256);
        rasterA.Render(front);

        var reverse = new SceneProjection(overlap.Reverse().ToArray());
        reverse.Update(0, 1.55f, 256, 256, 1600, Vector2.Zero, false);
        var rasterB = new DepthRasterizer(256, 256);
        rasterB.Render(reverse);

        Assert.Equal(rasterA.Pixels, rasterB.Pixels);
    }

    [Fact]
    public void FrontAndExposedBackFacesBothRender()
    {
        SceneFace[] overlap =
        [
            new([new(0, 0, 0), new(1000, 0, 0), new(1000, 1000, 0), new(0, 1000, 0)], "#FF0000"),
            new(
                [new(200, 200, 500), new(800, 200, 500), new(800, 800, 500), new(200, 800, 500)],
                "#00FF00"
            ),
        ];
        var projection = new SceneProjection(overlap);
        projection.Update(0, 1.55f, 256, 256, 1600, Vector2.Zero, false);
        var raster = new DepthRasterizer(256, 256);
        raster.Render(projection);

        Assert.Contains(raster.Pixels, p => p == unchecked((int)0xFF00FF00));
        Assert.Contains(raster.Pixels, p => p == unchecked((int)0xFFFF0000));
    }

    [Fact]
    public void SharedTriangleEdgesHaveNoBackgroundCracks()
    {
        Vector3[] convex =
        [
            new(-500, -500, 0),
            new(500, -500, 0),
            new(500, 500, 0),
            new(-500, 500, 0),
        ];
        var projection = new SceneProjection([new(convex, "#FFFFFF")]);
        projection.Update(0, MathF.PI / 2, 200, 200, 1000, Vector2.Zero, false);
        var raster = new DepthRasterizer(200, 200);
        raster.Render(projection);

        for (var y = 15; y < 185; y++)
        for (var x = 5; x < 195; x++)
            Assert.NotEqual(unchecked((int)0xFF17242A), raster.Pixels[y * 200 + x]);
    }

    [Fact]
    public void FrameBufferClearFillsPixelsAndDepth()
    {
        var buffer = new RenderFrameBuffer(4, 3);
        buffer.Clear();
        Assert.All(buffer.Pixels, p => Assert.Equal(unchecked((int)0xFF17242A), p));
        Assert.All(buffer.Depth, d => Assert.Equal(double.NegativeInfinity, d));
    }
}
