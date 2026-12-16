using HomeBuilder.Infrastructure.Catalog;
using HomeBuilder.Infrastructure.Persistence;
using HomeBuilder.Infrastructure.Recovery;
using HomeBuilder.Presentation.ViewModels;

namespace HomeBuilder.Application.UnitTests;

/// <summary>
/// Очистка числового поля в UI даёт null; ViewModel обязана принимать null
/// (без ошибки привязки) и отклонять применение с понятным статусом.
/// </summary>
public class ClearedNumericFieldTests
{
    private static MainViewModel NewVm()
    {
        var repo = new JsonPlanRepository();
        return new MainViewModel(
            repo,
            repo,
            repo,
            new FilePlanRecoveryStore(),
            new EmbeddedInteriorCatalog()
        );
    }

    [Fact]
    public void ClearedFurnitureWidthApplyRejected()
    {
        var vm = NewVm();
        var item = vm.Document.Furniture[0];
        vm.Select(item.Id);
        var width = item.Width;

        vm.EditWidth = null;
        vm.ApplyPropertiesCommand.Execute(null);

        Assert.Equal(width, item.Width);
        Assert.Equal("Укажите название и размеры от 100 до 20 000 мм.", vm.Status);
    }

    [Fact]
    public void ClearedRotationApplyRejected()
    {
        var vm = NewVm();
        var item = vm.Document.Furniture[0];
        vm.Select(item.Id);
        var rotation = item.RotationDegrees;

        vm.EditRotation = null;
        vm.ApplyPropertiesCommand.Execute(null);

        Assert.Equal(rotation, item.RotationDegrees);
        Assert.Equal("Укажите название и размеры от 100 до 20 000 мм.", vm.Status);
    }

    [Fact]
    public void ClearedWallLengthApplyRejected()
    {
        var vm = NewVm();
        var wall = vm.Document.Walls[0];
        vm.Select(wall.Id);
        var length = wall.Length;

        vm.EditWallLength = null;
        vm.ApplyWallPropertiesCommand.Execute(null);

        Assert.Equal(length, wall.Length);
        Assert.StartsWith("Длина стены:", vm.Status);
    }

    [Fact]
    public void ClearedLevelHeightRenameRejected()
    {
        var vm = NewVm();
        var height = vm.Document.ActiveLevel.StoreyHeight;

        vm.LevelHeightDraft = null;
        vm.RenameLevelCommand.Execute(null);

        Assert.Equal(height, vm.Document.ActiveLevel.StoreyHeight);
        Assert.Equal("Высота этажа должна быть от 2200 до 10000 мм.", vm.Status);
    }

    [Fact]
    public void ValidWidthStillApplies()
    {
        var vm = NewVm();
        var item = vm.Document.Furniture[0];
        vm.Select(item.Id);

        vm.EditWidth = 1600;
        vm.EditDepth = 1900;
        vm.ApplyPropertiesCommand.Execute(null);

        Assert.Equal(1600, item.Width);
        Assert.Equal(1900, item.Depth);
    }
}
