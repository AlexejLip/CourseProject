using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using HomeBuilder.Application;
using HomeBuilder.Domain;
using HomeBuilder.Presentation.Controls;
using Window = Avalonia.Controls.Window;

namespace HomeBuilder.Presentation.Views;

public sealed class ThreeDWindow : Window
{
    public ThreeDWindow(PlanDocument document, int initialRoomIndex = 0)
    {
        Title = "HomeBuilder · 3D студия";
        Width = 1200;
        Height = 800;
        MinWidth = 820;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#17242A"));
        var view = new ThreeDView { Document = document };
        Deactivated += (_, _) => view.PauseWalking();
        var reset = new Button { Content = "⌖ Вписать", Classes = { "light" } };
        reset.Click += (_, _) => view.Reset();
        var top = new Button { Content = "Вид сверху", Classes = { "light" } };
        top.Click += (_, _) => view.Top();
        var walls = new CheckBox
        {
            Content = "Полные стены",
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        };
        walls.IsCheckedChanged += (_, _) => view.SetFullWalls(walls.IsChecked == true);
        var levels = new CheckBox
        {
            Content = "Все этажи",
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        };
        levels.IsCheckedChanged += (_, _) => view.SetAllLevels(levels.IsChecked == true);
        var quality = new CheckBox
        {
            Content = "Плавное вращение",
            IsChecked = true,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        };
        quality.IsCheckedChanged += (_, _) =>
        {
            view.AdaptiveQuality = quality.IsChecked == true;
            view.InvalidateVisual();
        };
        var walking = new ToggleButton { Content = "◉ Гулять", Classes = { "accent" } };
        var rooms = new ComboBox
        {
            ItemsSource = document
                .Rooms.Select((r, i) => $"{i + 1}. {r.Name} · {r.AreaSquareMeters:F1} м²")
                .ToArray(),
            SelectedIndex =
                document.Rooms.Count > 0
                    ? Math.Clamp(initialRoomIndex, 0, document.Rooms.Count - 1)
                    : -1,
            MinWidth = 180,
            MaxWidth = 260,
            IsEnabled = document.Rooms.Count > 0,
        };
        var enter = new Button
        {
            Content = "Войти в комнату",
            Classes = { "light" },
            IsEnabled = false,
        };
        enter.Click += (_, _) => view.EnterRoom(rooms.SelectedIndex);
        var syncing = false;
        walking.IsCheckedChanged += (_, _) =>
        {
            if (syncing)
                return;
            view.SetWalking(walking.IsChecked == true, Math.Max(0, rooms.SelectedIndex));
            syncing = true;
            walking.IsChecked = view.IsWalking;
            syncing = false;
            walking.Content = view.IsWalking ? "◉ Завершить прогулку" : "◉ Гулять";
            reset.Content = view.IsWalking ? "К началу" : "⌖ Вписать";
            enter.IsEnabled = view.IsWalking;
            top.IsEnabled = walls.IsEnabled = levels.IsEnabled = !view.IsWalking;
        };
        var diagnostics = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.Parse("#9DB7BC")),
            FontSize = 11,
            Margin = new Thickness(18, 8),
        };
        string? exportMessage = null;
        DateTime exportMessageUntil = DateTime.MinValue;
        void UpdateDiagnostics() =>
            diagnostics.Text =
                $"{(DateTime.UtcNow < exportMessageUntil ? exportMessage : view.WalkStatus)}\n{view.Diagnostics}";
        view.WalkChanged += UpdateDiagnostics;
        var snapshot = new Button { Content = "Снимок PNG", Classes = { "light" } };
        snapshot.Click += async (_, _) =>
        {
            view.PauseWalking();
            try
            {
                var file = await StorageProvider.SaveFilePickerAsync(
                    new FilePickerSaveOptions
                    {
                        Title = "Сохранить вид комнаты",
                        SuggestedFileName = view.IsWalking ? "homebuilder-walk.png" : "homebuilder-3d.png",
                        DefaultExtension = "png",
                        FileTypeChoices = [new("PNG") { Patterns = ["*.png"] }],
                    }
                );
                if (file is null)
                    return;
                view.SaveSnapshot(file.Path.LocalPath);
                exportMessage = "Снимок сохранён: " + file.Path.LocalPath;
                exportMessageUntil = DateTime.UtcNow.AddSeconds(8);
                UpdateDiagnostics();
            }
            catch (Exception ex)
            {
                exportMessage = "Не удалось сохранить снимок: " + ex.Message;
                exportMessageUntil = DateTime.UtcNow.AddSeconds(8);
                UpdateDiagnostics();
            }
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(.5) };
        timer.Tick += (_, _) => UpdateDiagnostics();
        Opened += (_, _) =>
        {
            timer.Start();
            UpdateDiagnostics();
        };
        Closed += (_, _) => timer.Stop();
        var toolbar = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { walking, rooms, enter, reset, top, walls, quality, levels, snapshot },
        };
        foreach (var child in toolbar.Children)
            child.Margin = new Thickness(0, 0, 14, 6);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto,Auto"),
            Children =
            {
                view,
                new Border
                {
                    [Grid.RowProperty] = 1,
                    Background = new SolidColorBrush(Color.Parse("#20363C")),
                    Padding = new Thickness(16, 10),
                    Child = toolbar,
                },
                new Border { [Grid.RowProperty] = 2, Child = diagnostics },
            },
        };
    }
}
