using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using FloorPlan.Presentation;
using FloorPlan.Presentation.ViewModels;
using FloorPlan.Presentation.Views;

internal static class RenderChecks
{
    public static void Run(string directory)
    {
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().SetupWithoutStarting();
        Directory.CreateDirectory(directory);
        var vm=new MainViewModel();var window=new MainWindow{DataContext=vm};
        var content=(Control)window.Content!;
        Render(content,1536,900,Path.Combine(directory,"forma-editor.png"));
        vm.Select(vm.Document.Walls[0].Id);vm.CornerRadius=600;vm.RoundCornerCommand.Execute(null);
        Render(content,1536,900,Path.Combine(directory,"forma-rounded-corner.png"));
        var three=new ThreeDView{Document=vm.Document};
        Render(three,1200,760,Path.Combine(directory,"forma-3d.png"));
        // Render the same geometry twice to exercise path reuse and renderer caching.
        three.Orbit(.25f,.1f);Render(three,1200,760,Path.Combine(directory,"forma-3d-repeat.png"));
        three.SetFullWalls(true);Render(three,1200,760,Path.Combine(directory,"forma-3d-full.png"));
        vm.DuplicateLevelCommand.Execute(null);three.Document=vm.Document;three.SetAllLevels(true);
        Render(three,1200,900,Path.Combine(directory,"forma-building.png"));
        vm.NewDemo();var walkingView=new ThreeDView{Document=vm.Document};
        if(!walkingView.SetWalking(true))throw new Exception("Cannot enter walk mode in demo room.");
        Render(walkingView,1200,760,Path.Combine(directory,"forma-walk.png"));
        walkingView.SaveSnapshot(Path.Combine(directory,"forma-walk-snapshot.png"));
        walkingView.SetWalking(false);Render(walkingView,1200,760,Path.Combine(directory,"forma-walk-exit.png"));
        var help=new HelpWindow();Render((Control)help.Content!,920,720,Path.Combine(directory,"forma-help.png"));
        var gallery=new FloorPlan.Application.PlanDocument();
        for(var i=0;i<FloorPlan.Domain.InteriorCatalog.Furniture.Length;i++)gallery.Furniture.Add(FloorPlan.Domain.InteriorCatalog.Furniture[i].Create(new System.Numerics.Vector2(i%7*3400,i/7*3100)));
        var galleryView=new ThreeDView{Document=gallery};galleryView.Top();Render(galleryView,1800,1400,Path.Combine(directory,"forma-model-gallery.png"));
        Console.WriteLine($"Rendered editor, corner and 3D previews in {directory}");
    }
    private static void Render(Control control,int width,int height,string path)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        control.Measure(new Size(width,height));control.Arrange(new Rect(0,0,width,height));control.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        using var bitmap=new RenderTargetBitmap(new PixelSize(width,height),new Vector(96,96));bitmap.Render(control);bitmap.Save(path,PngBitmapEncoderOptions.Default);
    }
}
