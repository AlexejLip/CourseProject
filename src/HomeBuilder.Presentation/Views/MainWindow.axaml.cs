using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using HomeBuilder.Application;
using HomeBuilder.Presentation.ViewModels;

namespace HomeBuilder.Presentation.Views;

public partial class MainWindow : Window
{
    private bool allowClose;
    private bool dialogOpen;
    private bool shown;
    private readonly DispatcherTimer autosave = new() { Interval = TimeSpan.FromSeconds(45) };
    private string? lastRecoveryState;
    private bool recoverySaving,
        recoveryErrorReported;
    private string RecoveryPath => Vm.RecoveryPath;

    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            shown = true;
            autosave.Start();
        };
        Closed += (_, _) => autosave.Stop();
        autosave.Tick += async (_, _) =>
        {
            if (recoverySaving || dialogOpen || DataContext is not MainViewModel vm || !vm.IsDirty)
                return;
            var state = vm.SerializeDocument();
            if (state == lastRecoveryState)
                return;
            recoverySaving = true;
            try
            {
                await Task.Run(() => vm.WriteRecovery(state));
                lastRecoveryState = state;
                recoveryErrorReported = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!recoveryErrorReported)
                    vm.Status = $"Автокопия не создана: {ex.Message}. Сохраните проект Ctrl+S.";
                recoveryErrorReported = true;
            }
            finally
            {
                recoverySaving = false;
            }
        };
        MainViewModel? connected = null;
        DataContextChanged += (_, _) =>
        {
            if (connected is not null)
                connected.ThreeDRequested -= OpenThreeD;
            connected = DataContext as MainViewModel;
            if (connected is not null)
                connected.ThreeDRequested += OpenThreeD;
        };
        AddHandler(KeyDownEvent, Shortcut, RoutingStrategies.Tunnel);
        Closing += async (_, e) =>
        {
            if (allowClose || DataContext is not MainViewModel model || !model.IsDirty)
                return;
            e.Cancel = true;
            if (dialogOpen)
                return;
            if (await ConfirmChanges())
            {
                allowClose = true;
                Close();
            }
        };
    }

    private MainViewModel Vm => (MainViewModel)DataContext!;

    private async void HelpClick(object? sender, RoutedEventArgs e) =>
        await new HelpWindow().ShowDialog(this);

    private async void LevelsClick(object? sender, RoutedEventArgs e)
    {
        var dialog = new Window
        {
            Title = "Этажи и восстановление",
            Width = 460,
            Height = 470,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
        };
        var name = new TextBox { Text = Vm.Document.ActiveLevel.Name, MaxLength = 80 };
        var height = new NumericUpDown
        {
            FormatString = "0",
            Value = (decimal)Vm.Document.ActiveLevel.StoreyHeight,
            Minimum = 2200,
            Maximum = 10000,
            Increment = 100,
        };
        var rename = new Button
        {
            Content = "Применить параметры",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
        };
        var remove = new Button { Content = "Удалить этот этаж", IsEnabled = Vm.CanRemoveLevel };
        var exists = File.Exists(RecoveryPath);
        var recover = new Button { Content = "Восстановить автокопию", IsEnabled = exists };
        var recoveryInfo = new TextBlock
        {
            Text = exists
                ? $"Последняя автокопия: {File.GetLastWriteTime(RecoveryPath):dd.MM.yyyy HH:mm}"
                : "Автокопия создаётся раз в 45 секунд при наличии изменений.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            FontSize = 12,
        };
        var close = new Button { Content = "Готово" };
        dialog.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(22),
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Название активного этажа" },
                name,
                new TextBlock { Text = "Высота этажа для обзора здания, мм" },
                height,
                rename,
                remove,
                recoveryInfo,
                recover,
                close,
            },
        };
        rename.Click += (_, _) =>
        {
            Vm.LevelNameDraft = name.Text ?? "";
            Vm.LevelHeightDraft = height.Value ?? 3000;
            Vm.RenameLevelCommand.Execute(null);
            dialog.Close();
        };
        remove.Click += (_, _) =>
        {
            Canvas.CancelDrawing();
            Vm.RemoveLevelCommand.Execute(null);
            dialog.Close();
        };
        recover.Click += (_, _) => dialog.Close(true);
        close.Click += (_, _) => dialog.Close(false);
        var shouldRecover = await dialog.ShowDialog<bool>(this);
        if (shouldRecover)
        {
            try
            {
                // Capture before the save prompt, which may allow another autosave tick.
                var state = await File.ReadAllTextAsync(RecoveryPath);
                Vm.ValidateDocument(state);
                if (!await ConfirmChanges())
                    return;
                Canvas.CancelDrawing();
                Vm.LoadJson(state, RecoveryPath);
                Vm.MarkRecovered();
            }
            catch (Exception ex)
            {
                Vm.Status = $"Автокопия недоступна: {ex.Message}";
            }
        }
    }

    private void CatalogSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (
            shown
            && DataContext is MainViewModel vm
            && e.AddedItems.Count > 0
            && e.AddedItems[0] is HomeBuilder.Domain.FurnitureSpec
        )
            vm.SetTool(PlanTool.Furniture);
    }

    private async void OpenThreeD()
    {
        var dialog = new ThreeDWindow(Vm.Document, Vm.SelectedRoomIndex);
        await dialog.ShowDialog(this);
    }

    private static FilePickerFileType JsonType =>
        new("HomeBuilder plan") { Patterns = ["*.homebuilder.json", "*.json"] };

    private async void NewClick(object? sender, RoutedEventArgs e)
    {
        if (!await ConfirmChanges())
            return;
        Canvas.CancelDrawing();
        Vm.NewBlank();
    }

    private async void Shortcut(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            e.Handled = true;
            HelpClick(this, new());
            return;
        }
        if (dialogOpen || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;
        switch (e.Key)
        {
            case Key.S:
                e.Handled = true;
                await Save(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                break;
            case Key.O:
                e.Handled = true;
                OpenClick(this, new());
                break;
            case Key.N:
                e.Handled = true;
                NewClick(this, new());
                break;
            case Key.Z:
                if (e.Source is TextBox)
                    return;
                e.Handled = true;
                Canvas.CancelDrawing();
                Vm.Editor.UndoCommand.Execute(null);
                break;
            case Key.Y:
                if (e.Source is TextBox)
                    return;
                e.Handled = true;
                Canvas.CancelDrawing();
                Vm.Editor.RedoCommand.Execute(null);
                break;
            case Key.D:
                if (e.Source is TextBox)
                    return;
                e.Handled = true;
                Vm.DuplicateSelectionCommand.Execute(null);
                break;
        }
    }

    private async Task<bool> ConfirmChanges()
    {
        if (!Vm.IsDirty)
            return true;
        dialogOpen = true;
        try
        {
            var dialog = new Window
            {
                Title = "Несохранённые изменения",
                Width = 460,
                Height = 210,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };
            var save = new Button { Content = "Сохранить" };
            var discard = new Button { Content = "Не сохранять" };
            var cancel = new Button { Content = "Отмена" };
            var buttons = new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Spacing = 10,
            };
            buttons.Children.Add(save);
            buttons.Children.Add(discard);
            buttons.Children.Add(cancel);
            var content = new StackPanel { Margin = new Avalonia.Thickness(24), Spacing = 24 };
            content.Children.Add(
                new TextBlock
                {
                    Text = "Сохранить изменения текущего плана?",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                }
            );
            content.Children.Add(buttons);
            dialog.Content = content;
            save.Click += (_, _) => dialog.Close(1);
            discard.Click += (_, _) => dialog.Close(2);
            cancel.Click += (_, _) => dialog.Close(0);
            var choice = await dialog.ShowDialog<int>(this);
            return choice == 2 || (choice == 1 && await Save(false));
        }
        finally
        {
            dialogOpen = false;
        }
    }

    private async void OpenClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!await ConfirmChanges())
            return;
        var files = await StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Открыть план",
                AllowMultiple = false,
                FileTypeFilter = [JsonType],
            }
        );
        if (files.Count == 0)
            return;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            Vm.LoadJson(await reader.ReadToEndAsync(), files[0].Path.LocalPath);
        }
        catch (Exception ex)
        {
            Vm.Status = $"Не удалось открыть файл: {ex.Message}";
        }
    }

    private async void SaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        await Save(false);

    private async Task<bool> Save(bool saveAs)
    {
        try
        {
            var file =
                Vm.FilePath is not null && !saveAs
                    ? null
                    : await StorageProvider.SaveFilePickerAsync(
                        new FilePickerSaveOptions
                        {
                            Title = "Сохранить план",
                            SuggestedFileName = "homebuilder-plan.homebuilder.json",
                            DefaultExtension = "homebuilder.json",
                            FileTypeChoices = [JsonType],
                        }
                    );
            var path = saveAs ? file?.Path.LocalPath : Vm.FilePath ?? file?.Path.LocalPath;
            if (path is null)
                return false;
            await Vm.SavePlanAsync(path);
            Vm.MarkSaved(path);
            return true;
        }
        catch (Exception ex)
        {
            Vm.Status = $"Не удалось сохранить файл: {ex.Message}";
            return false;
        }
    }

    private async void ExportClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(
                new FilePickerSaveOptions
                {
                    Title = "Экспортировать SVG",
                    SuggestedFileName = "homebuilder-plan.svg",
                    DefaultExtension = "svg",
                    FileTypeChoices = [new("SVG") { Patterns = ["*.svg"] }],
                }
            );
            if (file is null)
                return;
            Vm.SaveSvg(file.Path.LocalPath);
            Vm.Status = "SVG экспортирован.";
        }
        catch (Exception ex)
        {
            Vm.Status = $"Не удалось экспортировать: {ex.Message}";
        }
    }
}
