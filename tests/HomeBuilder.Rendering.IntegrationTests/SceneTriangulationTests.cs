using System.Numerics;
using HomeBuilder.Rendering;

namespace HomeBuilder.Rendering.IntegrationTests;

public class SceneTriangulationTests
{
    [Fact]
    public void ConcavePolygonPreservesAreaWithoutFillingCutout()
    {
        Vector3[] lShape =
        [
            new(0, 0, 0),
            new(6000, 0, 0),
            new(6000, 2000, 0),
            new(3000, 2000, 0),
            new(3000, 5000, 0),
            new(0, 5000, 0),
        ];
        var triangles = MeshTriangulation.Triangulate(lShape);
        double area = 0;
        for (var i = 0; i < triangles.Length; i += 3)
            area +=
                Vector3
                    .Cross(
                        lShape[triangles[i + 1]] - lShape[triangles[i]],
                        lShape[triangles[i + 2]] - lShape[triangles[i]]
                    )
                    .Length() / 2;
        Assert.Equal(21_000_000, area, 0);
    }

    [Fact]
    public void ConvexPolygonProducesTriangles()
    {
        Vector3[] square = [new(0, 0, 0), new(1000, 0, 0), new(1000, 1000, 0), new(0, 1000, 0)];
        Assert.True(MeshTriangulation.Triangulate(square).Length >= 6);
    }
}
