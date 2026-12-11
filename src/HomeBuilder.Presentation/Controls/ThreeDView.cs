using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using HomeBuilder.Domain;
using HomeBuilder.Presentation.ViewModels;
using HomeBuilder.Rendering;

namespace HomeBuilder.Presentation.Controls;

public sealed class ThreeDView : Control
{
    private readonly ThreeDViewModel vm = new();
    private WriteableBitmap? raster;

    private sealed class RenderBuffer(int width, int height) : IDisposable
    {
        public WriteableBitmap Bitmap { get; } =
            new(
                new PixelSize(width, height),
                new Avalonia.Vector(96, 96),
                Avalonia.Platform.PixelFormat.Bgra8888,
                Avalonia.Platform.AlphaFormat.Opaque
            );

        public void Dispose() => Bitmap.Dispose();
    }

    private RenderBuffer? fullBuffer,
        fastBuffer;
    private readonly DispatcherTimer frameTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(16),
    };
    private readonly DispatcherTimer settleTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(160),
    };
    private readonly DispatcherTimer walkTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly HashSet<Key> heldKeys = [];
    private long walkTick;
    public bool IsWalking => vm.IsWalking;
    public string WalkStatus => vm.WalkStatus;
    public event Action? WalkChanged;
    private static readonly Pen MapWallPen = new(Brushes.White, 2);
    private static readonly Pen MapDirectionPen = new(Brushes.Aquamarine, 3);
    private readonly FormattedText walkHint = new(
        "WASD / стрелки · ЛКМ: осмотр · Shift: быстрее · Esc: пауза",
        System.Globalization.CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface("Inter"),
        12,
        Brushes.White
    );
    private readonly FormattedText pauseHint = new(
        "Нажмите на сцену, чтобы продолжить прогулку",
        System.Globalization.CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface("Inter"),
        12,
        Brushes.White
    );
    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.Parse("#17242A"));
    private static readonly IBrush HudBrush = new SolidColorBrush(Color.Parse("#263A40"));
    private static readonly Pen HudPen = new(new SolidColorBrush(Color.Parse("#49636A")), 1);
    private readonly FormattedText hint = new(
        "3D · мышь: вращение · средняя кнопка: сдвиг",
        System.Globalization.CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface("Inter"),
        12,
        Brushes.White
    );
    private Point last;
    private bool rotating,
        panning,
        pending,
        quick,
        projectionDirty = true;
    private Size lastSize;
    private bool adaptiveQuality = true;

    public bool FullWalls => vm.FullWalls;
    public bool AllLevels => vm.AllLevels;

    public bool AdaptiveQuality
    {
        get => adaptiveQuality;
        set
        {
            adaptiveQuality = value;
            RequestFrame();
        }
    }

    public double LastFrameMilliseconds { get; private set; }
    public string Diagnostics =>
        $"{vm.Projection?.VisibleCount ?? 0} / {vm.Projection?.Faces.Length ?? 0} граней · {LastFrameMilliseconds:F1} мс подготовки кадра";

    public PlanDocument? Document
    {
        get => vm.Document;
        set => vm.Document = value;
    }

    public ThreeDView()
    {
        Focusable = true;
        ClipToBounds = true;
        vm.Changed += RequestFrame;
        vm.WalkChanged += () => WalkChanged?.Invoke();
        PointerPressed += Pressed;
        PointerMoved += Moved;
        PointerReleased += Released;
        PointerWheelChanged += Wheel;
        KeyDown += WalkingKeyDown;
        KeyUp += WalkingKeyUp;
        LostFocus += (_, _) => PauseWalking();
        walkTimer.Tick += (_, _) => UpdateWalking();
        PointerCaptureLost += (_, _) =>
        {
            rotating = false;
            panning = false;
            quick = false;
            RequestFrame();
        };
        frameTimer.Tick += (_, _) =>
        {
            frameTimer.Stop();
            pending = false;
            InvalidateVisual();
        };
        settleTimer.Tick += (_, _) =>
        {
            settleTimer.Stop();
            quick = false;
            RequestFrame();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            frameTimer.Stop();
            settleTimer.Stop();
            walkTimer.Stop();
            heldKeys.Clear();
            pending = false;
            fullBuffer?.Dispose();
            fastBuffer?.Dispose();
            fullBuffer = null;
            fastBuffer = null;
            raster = null;
            projectionDirty = true;
        };
    }

    public void Reset() => vm.Reset();

    public void Top() => vm.Top();

    public void Orbit(float horizontal, float vertical) => vm.Orbit(horizontal, vertical);

    public void SetFullWalls(bool value) => vm.SetFullWalls(value);

    public void SetAllLevels(bool value) => vm.SetAllLevels(value);

    public bool SetWalking(bool value, int roomIndex = 0)
    {
        heldKeys.Clear();
        var result = vm.SetWalking(value, roomIndex);
        if (result)
            Focus();
        return result;
    }

    public bool EnterRoom(int index)
    {
        heldKeys.Clear();
        walkTimer.Stop();
        var result = vm.EnterRoom(index);
        if (result)
            Focus();
        return result;
    }

    public void PauseWalking()
    {
        heldKeys.Clear();
        walkTimer.Stop();
        rotating = false;
        panning = false;
        vm.PauseWalking();
    }

    public void SaveSnapshot(string path)
    {
        PauseWalking();
        var width = 1600;
        var height = Math.Clamp(
            (int)(width * Math.Max(1, Bounds.Height) / Math.Max(1, Bounds.Width)),
            300,
            1600
        );
        var buffer = vm.Rasterize(width, height, false, width / (float)Math.Max(1, Bounds.Width));
        using var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Avalonia.Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888,
            Avalonia.Platform.AlphaFormat.Opaque
        );
        using (var locked = bitmap.Lock())
            for (var row = 0; row < height; row++)
                Marshal.Copy(
                    buffer.Pixels,
                    row * width,
                    locked.Address + row * locked.RowBytes,
                    width
                );
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        RequestFrame();
    }

    private void UpdateWalking()
    {
        var now = Stopwatch.GetTimestamp();
        var seconds = (float)Stopwatch.GetElapsedTime(walkTick, now).TotalSeconds;
        walkTick = now;
        if (!IsWalking || !IsFocused || heldKeys.Count == 0)
            return;
        float Axis(Key positive, Key negative) =>
            (heldKeys.Contains(positive) ? 1 : 0) - (heldKeys.Contains(negative) ? 1 : 0);
        var forward = Axis(Key.W, Key.S) + Axis(Key.Up, Key.Down);
        var sideways = Axis(Key.D, Key.A);
        var turn = Axis(Key.Right, Key.Left) + Axis(Key.E, Key.Q);
        vm.TickWalk(
            seconds,
            forward,
            sideways,
            turn,
            heldKeys.Contains(Key.LeftShift) || heldKeys.Contains(Key.RightShift)
        );
    }

    private static bool WalkKey(Key key) =>
        key
            is Key.W
                or Key.A
                or Key.S
                or Key.D
                or Key.Up
                or Key.Down
                or Key.Left
                or Key.Right
                or Key.Q
                or Key.E
                or Key.LeftShift
                or Key.RightShift;

    private void WalkingKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsWalking)
            return;
        if (e.Key == Key.Escape)
        {
            PauseWalking();
            e.Handled = true;
            return;
        }
        if (vm.WalkPaused)
            return;
        if (WalkKey(e.Key))
        {
            if (heldKeys.Count == 0)
                walkTick = Stopwatch.GetTimestamp();
            heldKeys.Add(e.Key);
            walkTimer.Start();
            RequestFrame();
            e.Handled = true;
        }
    }

    private void WalkingKeyUp(object? sender, KeyEventArgs e)
    {
        if (WalkKey(e.Key))
        {
            heldKeys.Remove(e.Key);
            if (heldKeys.Count == 0)
                walkTimer.Stop();
            if (IsWalking)
            {
                RequestFrame();
                e.Handled = true;
            }
        }
    }

    private void RequestFrame()
    {
        projectionDirty = true;
        if (pending)
            return;
        pending = true;
        frameTimer.Start();
    }

    public override void Render(DrawingContext dc)
    {
        base.Render(dc);
        dc.DrawRectangle(BackgroundBrush, null, new Rect(Bounds.Size));
        if (vm.Projection is null)
            return;
        if (projectionDirty || Bounds.Size != lastSize)
        {
            var watch = Stopwatch.StartNew();
            var fast =
                AdaptiveQuality
                && (rotating || panning || quick || IsWalking && heldKeys.Count > 0);
            var scale = fast ? .7f : 1f;
            scale = Math.Min(scale, 1600 / (float)Math.Max(1, Bounds.Width));
            var width = Math.Max(1, (int)(Bounds.Width * scale));
            var height = Math.Max(1, (int)(Bounds.Height * scale));
            var buffer = vm.Rasterize(width, height, fast, scale);
            ref var target = ref (fast ? ref fastBuffer : ref fullBuffer);
            if (
                target is null
                || target.Bitmap.PixelSize.Width != width
                || target.Bitmap.PixelSize.Height != height
            )
            {
                target?.Dispose();
                target = new(width, height);
            }
            raster = target.Bitmap;
            using (var locked = raster.Lock())
                if (locked.RowBytes == width * 4)
                    Marshal.Copy(buffer.Pixels, 0, locked.Address, buffer.Pixels.Length);
                else
                    for (var row = 0; row < height; row++)
                        Marshal.Copy(
                            buffer.Pixels,
                            row * width,
                            locked.Address + row * locked.RowBytes,
                            width
                        );
            LastFrameMilliseconds = watch.Elapsed.TotalMilliseconds;
            projectionDirty = false;
            lastSize = Bounds.Size;
        }
        if (raster is not null)
            dc.DrawImage(raster, new Rect(raster.Size), new Rect(Bounds.Size));
        var hudWidth = Math.Min(Bounds.Width - 36, IsWalking ? 550 : 340);
        dc.DrawRectangle(HudBrush, HudPen, new Rect(18, 18, Math.Max(1, hudWidth), 40), 8, 8);
        dc.DrawText(
            IsWalking ? (IsFocused && !vm.WalkPaused ? walkHint : pauseHint) : hint,
            new Point(30, 30)
        );
        if (IsWalking)
            DrawMiniMap(dc);
    }

    private void DrawMiniMap(DrawingContext dc)
    {
        var document = vm.Document;
        var navigation = vm.Navigation;
        if (
            document is null
            || navigation is null
            || document.Walls.Count == 0
            || Bounds.Width < 400
            || Bounds.Height < 300
        )
            return;
        var mapMin = vm.MapMin;
        var mapMax = vm.MapMax;
        var area = new Rect(Bounds.Width - 218, Bounds.Height - 178, 200, 160);
        dc.DrawRectangle(HudBrush, HudPen, area, 10, 10);
        var scale = Math.Min(
            168 / Math.Max(1000, mapMax.X - mapMin.X),
            128 / Math.Max(1000, mapMax.Y - mapMin.Y)
        );
        var center = (mapMin + mapMax) / 2;
        Point Map(Vector2 p) =>
            new(area.Center.X + (p.X - center.X) * scale, area.Center.Y + (p.Y - center.Y) * scale);
        foreach (var wall in document.Walls)
            dc.DrawLine(MapWallPen, Map(wall.Start), Map(wall.End));
        var marker = Map(navigation.Position);
        var target = Map(navigation.Position + navigation.Forward * (15 / scale));
        dc.DrawLine(MapDirectionPen, marker, target);
        dc.DrawEllipse(Brushes.Aquamarine, null, marker, 4, 4);
    }

    private void Pressed(object? s, PointerPressedEventArgs e)
    {
        Focus();
        vm.ResumeWalking();
        var props = e.GetCurrentPoint(this).Properties;
        rotating = props.IsLeftButtonPressed;
        panning = !IsWalking && props.IsMiddleButtonPressed;
        if (!rotating && !panning)
            return;
        last = e.GetPosition(this);
        e.Pointer.Capture(this);
        RequestFrame();
    }

    private void Moved(object? s, PointerEventArgs e)
    {
        if (!rotating && !panning)
            return;
        var p = e.GetPosition(this);
        var d = p - last;
        last = p;
        if (panning)
            vm.PanBy(new Vector2((float)d.X, (float)d.Y));
        else
            vm.LookPixels((float)d.X, (float)d.Y);
        RequestFrame();
    }

    private void Released(object? s, PointerReleasedEventArgs e)
    {
        rotating = false;
        panning = false;
        quick = false;
        e.Pointer.Capture(null);
        RequestFrame();
    }

    private void Wheel(object? s, PointerWheelEventArgs e)
    {
        if (IsWalking)
        {
            e.Handled = true;
            return;
        }
        vm.Zoom((float)e.Delta.Y);
        quick = true;
        settleTimer.Stop();
        settleTimer.Start();
        RequestFrame();
        e.Handled = true;
    }
}
