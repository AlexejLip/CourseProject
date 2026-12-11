using System.Numerics;
using HomeBuilder.Application;
using HomeBuilder.Domain;

namespace HomeBuilder.Domain.UnitTests;

public class GeometryPrimitivesTests
{
    private static PlanDocument Rectangle()
    {
        var d = new PlanDocument();
        Vector2[] p = [new(0, 0), new(6000, 0), new(6000, 4000), new(0, 4000)];
        for (var i = 0; i < 4; i++)
            d.Walls.Add(new(Guid.NewGuid(), p[i], p[(i + 1) % 4]));
        d.RefreshRooms();
        return d;
    }

    [Fact]
    public void ClosedContourFormsRoomWithArea()
    {
        var d = Rectangle();
        Assert.Single(d.Rooms);
        Assert.Equal(24, d.Rooms[0].AreaSquareMeters, 1);
    }

    [Fact]
    public void PartitionWithTJunctionsCreatesTwoRooms()
    {
        var d = Rectangle();
        d.Walls.Add(new(Guid.NewGuid(), new(3000, 0), new(3000, 4000)));
        d.RefreshRooms();
        Assert.Equal(2, d.Rooms.Count);
        Assert.Equal(24, d.Rooms.Sum(r => r.AreaSquareMeters), 1);
    }

    [Fact]
    public void CrossingPartitionsCreateFourRooms()
    {
        var d = Rectangle();
        d.Walls.Add(new(Guid.NewGuid(), new(3000, 0), new(3000, 4000)));
        d.Walls.Add(new(Guid.NewGuid(), new(0, 2000), new(6000, 2000)));
        d.RefreshRooms();
        Assert.Equal(4, d.Rooms.Count);
    }

    [Fact]
    public void DanglingWallKeepsRoom()
    {
        var d = Rectangle();
        d.Walls.Add(new(Guid.NewGuid(), new(6000, 4000), new(8000, 4000)));
        d.RefreshRooms();
        Assert.Single(d.Rooms);
    }

    [Fact]
    public void OpenContourIsNotARoom()
    {
        var d = Rectangle();
        d.Walls.RemoveAt(0);
        d.RefreshRooms();
        Assert.Empty(d.Rooms);
    }

    [Theory]
    [InlineData("#82A899", true)]
    [InlineData("#GGGGGG", false)]
    [InlineData("82A899", false)]
    [InlineData(null, false)]
    public void ColorValidation(string? value, bool expected) =>
        Assert.Equal(expected, ColorOption.IsValid(value));
}
