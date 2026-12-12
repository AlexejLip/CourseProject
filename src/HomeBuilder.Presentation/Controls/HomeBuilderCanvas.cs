using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using HomeBuilder.Application;
using HomeBuilder.Domain;
using HomeBuilder.Presentation.ViewModels;
using HomeBuilder.Rendering;

namespace HomeBuilder.Presentation.Controls;

public sealed class HomeBuilderCanvas : Control
{
    private MainViewModel? vm;
    private Vector2? contourStart,
        lastVertex,
        preview;
    private FurnitureItem? dragged;
    private Vector2 dragStart,
        dragOffset;
    private bool panning;
    private Point lastPointer;
    private Size lastArrange;
    private Vector2 pan;
    private Vector2 center = new(3000, 2100);
    private float zoom = .13f;
    private PlanTool previousTool;

    private static IBrush Brush(string s) => new SolidColorBrush(Color.Parse(s));

    private static readonly IBrush Paper = Brush("#F5F7F6"),
        Ink = Brush("#28413D");

    public HomeBuilderCanvas()
    {
        Cursor = Cursor.Default;
        Focusable = true;
        ClipToBounds = true;
        DataContextChanged += (_, _) => Bind();
        PointerPressed += Pressed;
        PointerMoved += Moved;
        PointerReleased += Released;
        PointerWheelChanged += Wheel;
        KeyDown += KeyPressed;
        AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(Fit);
        PointerCaptureLost += (_, _) =>
        {
            if (dragged is not null)
            {
                vm?.CommitFurnitureMove(dragged, dragStart);
                dragged = null;
            }
            panning = false;
        };
    }

    private void Bind()
    {
        if (vm is not null)
        {
            vm.DocumentChanged -= Changed;
            vm.FitRequested -= ResetView;
        }
        vm = DataContext as MainViewModel;
        if (vm is not null)
        {
            vm.DocumentChanged += Changed;
            vm.FitRequested += ResetView;
            previousTool = vm.Editor.ActiveTool;
        }
        InvalidateVisual();
    }

    private void Changed()
    {
        if (vm?.Editor.ActiveTool != previousTool)
        {
            CancelDrawing();
            previousTool = vm?.Editor.ActiveTool ?? PlanTool.Select;
        }
        InvalidateVisual();
    }

    private void ResetView()
    {
        CancelDrawing();
        Fit();
    }

    public void CancelDrawing()
    {
        contourStart = null;
        lastVertex = null;
        preview = null;
        InvalidateVisual();
    }

    public void FinishDrawing()
    {
        if (
            vm is not null
            && contourStart is { } a
            && lastVertex is { } b
            && Vector2.Distance(a, b) > 50
        )
            vm.AddWall(b, a);
        CancelDrawing();
    }

    public void Fit()
    {
        var points = vm
            ?.Document.Walls.SelectMany(w => new[] { w.Start, w.End })
            .Concat(vm.Document.Furniture.SelectMany(f => f.Corners))
            .ToArray();
        if (points is not { Length: > 0 })
        {
            center = new(3000, 2100);
            zoom = .12f;
            pan = Vector2.Zero;
            InvalidateVisual();
            return;
        }
        var min = new Vector2(points.Min(p => p.X), points.Min(p => p.Y));
        var max = new Vector2(points.Max(p => p.X), points.Max(p => p.Y));
        center = (min + max) / 2;
        pan = Vector2.Zero;
        zoom = Math.Clamp(
            (float)
                Math.Min(
                    Math.Max(100, Bounds.Width - 160) / Math.Max(1000, max.X - min.X),
                    Math.Max(100, Bounds.Height - 160) / Math.Max(1000, max.Y - min.Y)
                ),
            .015f,
            .8f
        );
        InvalidateVisual();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        if (lastArrange != size)
        {
            lastArrange = size;
            InvalidateVisual();
        }
        return size;
    }

    public override void Render(DrawingContext dc)
    {
        base.Render(dc);
        dc.DrawRectangle(Paper, null, new Rect(Bounds.Size));
        if (vm is null)
            return;
        if (vm.ShowGrid)
            DrawGrid(dc);
        foreach (var room in vm.Document.Rooms)
        {
            DrawFloor(dc, room);
            if (vm.ShowDimensions)
            {
                var (min, max) = room.Bounds;
                var at = Screen((min + max) / 2);
                LabelBacked(
                    dc,
                    $"{room.Name} · {room.AreaSquareMeters:F1} м²",
                    new Point(at.X - 65, at.Y),
                    12,
                    "#475569"
                );
            }
        }
        foreach (var w in vm.Document.Walls)
        {
            var selected = vm.SelectionId == w.Id;
            dc.DrawLine(
                new Pen(Brush(selected ? "#169C80" : "#304B46"), Math.Max(3, w.Thickness * zoom)),
                Screen(w.Start),
                Screen(w.End)
            );
            if (selected)
            {
                dc.DrawEllipse(
                    Brush("#FFFFFF"),
                    new Pen(Brush("#169C80"), 2),
                    Screen(w.Start),
                    5,
                    5
                );
                dc.DrawEllipse(Brush("#FFFFFF"), new Pen(Brush("#169C80"), 2), Screen(w.End), 5, 5);
                Label(dc, "A", Screen(w.Start) + new Avalonia.Vector(8, 8), 12);
                Label(dc, "B", Screen(w.End) + new Avalonia.Vector(8, 8), 12);
            }
            if (vm.ShowDimensions && w.Length * zoom > 55)
            {
                var mid = Screen((w.Start + w.End) / 2);
                var delta = w.End - w.Start;
                var offset =
                    Math.Abs(delta.X) < Math.Abs(delta.Y)
                        ? new Avalonia.Vector(18, -23)
                        : new Avalonia.Vector(8, -23);
                Label(dc, $"{w.Length / 1000:F2} м", mid + offset, 11);
            }
        }
        foreach (var o in vm.Document.Openings)
            DrawOpening(dc, o);
        foreach (var f in vm.Document.Furniture.OrderBy(f => f.CatalogId.StartsWith("rug") ? 0 : 1))
            DrawFurniture(dc, f);
        if (lastVertex is { } a && preview is { } b)
        {
            dc.DrawLine(
                new Pen(Brush("#129C80"), 2, dashStyle: DashStyle.Dash),
                Screen(a),
                Screen(b)
            );
            var mid = Screen((a + b) / 2);
            Label(
                dc,
                $"{Vector2.Distance(a, b) / 1000:F2} м",
                mid + new Avalonia.Vector(10, -24),
                12,
                "#0A826A"
            );
            if (contourStart is { } start)
                dc.DrawEllipse(Brush("#FFFFFF"), new Pen(Brush("#129C80"), 2), Screen(start), 6, 6);
        }
        dc.DrawRectangle(
            Brush("#FFFFFF"),
            new Pen(Brush("#DAE5E0"), 1),
            new Rect(16, 16, 156, 34),
            8,
            8
        );
        Label(dc, $"{vm.Editor.ToolName}  ·  {zoom / .14f * 100:F0}%", new Point(28, 24), 12);
        var y = Bounds.Height - 34;
        dc.DrawLine(new Pen(Ink, 2), new Point(24, y), new Point(124, y));
        dc.DrawLine(new Pen(Ink, 2), new Point(24, y - 4), new Point(24, y + 4));
        dc.DrawLine(new Pen(Ink, 2), new Point(124, y - 4), new Point(124, y + 4));
        Label(dc, $"{100 / zoom / 1000:F2} м", new Point(48, y - 23), 10);
        Label(
            dc,
            "Колесо — масштаб · Средняя кнопка — перемещение",
            new Point(150, y - 8),
            10,
            "#7B928A"
        );
    }

    private void DrawGrid(DrawingContext dc)
    {
        var step = 500 * zoom;
        while (step < 20)
            step *= 2;
        var origin = Screen(Vector2.Zero);
        var pen = new Pen(Brush("#E0E8E4"), 1);
        for (var x = (origin.X % step + step) % step; x < Bounds.Width; x += step)
        for (var y = (origin.Y % step + step) % step; y < Bounds.Height; y += step)
            dc.DrawEllipse(Brush("#CBD9D2"), null, new Point(x, y), .8, .8);
    }

    private void DrawOpening(DrawingContext dc, Opening o)
    {
        var w = vm!.Document.Walls.Find(w => w.Id == o.WallId);
        if (w is null)
            return;
        var a = w.Start + w.Direction * o.Offset;
        var b = a + w.Direction * o.Width;
        var p = Screen(a);
        var q = Screen(b);
        dc.DrawLine(new Pen(Paper, Math.Max(7, w.Thickness * zoom + 3)), p, q);
        var color =
            vm.SelectionId == o.Id ? "#13A184"
            : o is Door ? o.ColorHex
            : "#4CA9C4";
        if (o is Door)
        {
            if (o.StyleId == "arch")
                return;
            if (o.StyleId == "sliding")
            {
                var n = new Vector2(-w.Direction.Y, w.Direction.X) * 35;
                dc.DrawLine(
                    new Pen(Brush(color), 3),
                    Screen(a + n),
                    Screen(a + (b - a) * .62f + n)
                );
                dc.DrawLine(
                    new Pen(Brush(color), 3),
                    Screen(a + (b - a) * .38f - n),
                    Screen(b - n)
                );
                return;
            }
            var normal =
                new Vector2(-w.Direction.Y, w.Direction.X)
                * (o is Door door && !door.OpensInward ? -1 : 1);
            if (o.StyleId == "double-door")
            {
                DrawLeaf(dc, a, a + w.Direction * o.Width / 2, normal, o.Width / 2, color);
                DrawLeaf(dc, b, b - w.Direction * o.Width / 2, normal, o.Width / 2, color);
                return;
            }
            DrawLeaf(dc, a, b, normal, o.Width, color);
        }
        else
        {
            dc.DrawLine(new Pen(Brush(color), 6), p, q);
            dc.DrawLine(new Pen(Brush("#DFF5F8"), 2), p, q);
            var parts = o.StyleId switch
            {
                "single" => 1,
                "triple" => 3,
                "panoramic" => 4,
                _ => 2,
            };
            var n = new Vector2(-w.Direction.Y, w.Direction.X) * w.Thickness * .6f;
            for (var i = 1; i < parts; i++)
            {
                var at = a + (b - a) * i / parts;
                dc.DrawLine(new Pen(Brush(color), 2), Screen(at - n), Screen(at + n));
            }
        }
    }

    private void DrawLeaf(
        DrawingContext dc,
        Vector2 a,
        Vector2 b,
        Vector2 normal,
        float width,
        string color
    )
    {
        var p = Screen(a);
        var q = Screen(b);
        var tip = a + normal * width;
        dc.DrawLine(new Pen(Brush(color), 2), p, Screen(tip));
        var arc = new StreamGeometry();
        var v = b - a;
        var clockwise = v.X * normal.Y - v.Y * normal.X > 0;
        using (var g = arc.Open())
        {
            g.BeginFigure(q, false);
            g.ArcTo(
                Screen(tip),
                new Size(width * zoom, width * zoom),
                0,
                false,
                clockwise ? SweepDirection.Clockwise : SweepDirection.CounterClockwise
            );
            g.EndFigure(false);
        }
        dc.DrawGeometry(null, new Pen(Brush(color), 1, dashStyle: DashStyle.Dash), arc);
    }

    private void DrawFurniture(DrawingContext dc, FurnitureItem f)
    {
        var clash = vm!.IsColliding(f);
        var selected = f.Id == vm.SelectionId;
        var corners = f.Corners.Select(Screen).ToArray();
        var parts = new List<SceneFace>();
        InteriorSceneBuilder.Furniture(parts, f);
        foreach (
            var part in parts.Where(face =>
                face.Points.All(p => Math.Abs(p.Z - face.Points[0].Z) < .01f)
            )
        )
            dc.DrawGeometry(
                Brush(clash ? "#FBE1DD" : part.Color),
                new Pen(Brush(clash ? "#D36B5E" : "#64786E"), .8),
                Polygon(part.Points.Select(p => Screen(new(p.X, p.Y))).ToArray())
            );
        if (selected)
            dc.DrawGeometry(null, new Pen(Brush("#099B7B"), 2), Polygon(corners));
        var at = Screen(f.Position);
        var label = f.Name.Split('·')[0].Trim();
        if (f.Width * zoom > 60)
            Label(dc, label, new Point(at.X - Math.Min(50, label.Length * 3), at.Y - 8), 11);
        if (selected)
            foreach (var p in corners)
                dc.DrawEllipse(Brush("#FFFFFF"), new Pen(Brush("#0B9F7C"), 2), p, 4, 4);
    }

    private void DrawFloor(DrawingContext dc, Room room)
    {
        var finish = vm!.Document.FloorFor(room);
        var polygon = Polygon(room.Boundary.Select(Screen).ToArray());
        dc.DrawGeometry(Brush(finish.ColorHex), null, polygon);
        if (finish.Pattern == FloorPattern.Concrete)
            return;
        using (dc.PushGeometryClip(polygon))
        {
            var (min, max) = room.Bounds;
            var spacing = finish.Pattern is FloorPattern.Tile or FloorPattern.Stone ? 600 : 220;
            var pen = new Pen(Brush("#40FFFFFF"), 1);
            var stepX = finish.Pattern is FloorPattern.Planks or FloorPattern.Parquet
                ? 1100
                : spacing;
            var row = 0;
            for (var y = min.Y; y <= max.Y; y += spacing, row++)
            {
                dc.DrawLine(pen, Screen(new(min.X, y)), Screen(new(max.X, y)));
                for (var x = min.X - (row % 2) * stepX / 2; x <= max.X; x += stepX)
                {
                    if (finish.Pattern == FloorPattern.Parquet)
                    {
                        dc.DrawLine(pen, Screen(new(x, y)), Screen(new(x + spacing, y + spacing)));
                        dc.DrawLine(
                            pen,
                            Screen(new(x + spacing, y + spacing)),
                            Screen(new(x + spacing * 2, y))
                        );
                    }
                    else
                        dc.DrawLine(pen, Screen(new(x, y)), Screen(new(x, y + spacing)));
                }
            }
        }
    }

    private static void Label(
        DrawingContext dc,
        string text,
        Point at,
        double size = 11,
        string color = "#3D5B51"
    ) =>
        dc.DrawText(
            new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Inter"),
                size,
                Brush(color)
            ),
            at
        );

    private static void LabelBacked(
        DrawingContext dc,
        string text,
        Point at,
        double size,
        string color
    )
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Inter"),
            size,
            Brush(color)
        );
        dc.DrawRectangle(
            Brush("#CCFFFFFF"),
            null,
            new Rect(at.X - 6, at.Y - 3, formatted.Width + 12, formatted.Height + 6),
            6,
            6
        );
        dc.DrawText(formatted, at);
    }

    private static StreamGeometry Polygon(IReadOnlyList<Point> points)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(points[0], true);
            for (var i = 1; i < points.Count; i++)
                g.LineTo(points[i]);
            g.EndFigure(true);
        }
        return geo;
    }

    private Point Screen(Vector2 p) =>
        new(
            Bounds.Width / 2 + pan.X + (p.X - center.X) * zoom,
            Bounds.Height / 2 + pan.Y + (p.Y - center.Y) * zoom
        );

    private Vector2 World(Point p) =>
        new(
            (float)((p.X - Bounds.Width / 2 - pan.X) / zoom + center.X),
            (float)((p.Y - Bounds.Height / 2 - pan.Y) / zoom + center.Y)
        );

    private Vector2 GridSnap(Vector2 p) =>
        vm?.GridSnap == true ? new(MathF.Round(p.X / 100) * 100, MathF.Round(p.Y / 100) * 100) : p;

    private Vector2 WallSnap(Vector2 raw)
    {
        var endpoint = vm!
            .Document.Walls.SelectMany(w => new[] { w.Start, w.End })
            .OrderBy(p => Vector2.Distance(p, raw))
            .FirstOrDefault();
        if (vm.Document.Walls.Count > 0 && Vector2.Distance(endpoint, raw) * zoom < 12)
            return endpoint;
        var p = GridSnap(raw);
        if (vm.AngleSnap && lastVertex is { } from)
        {
            var d = p - from;
            var a = MathF.Round(MathF.Atan2(d.Y, d.X) / (MathF.PI / 4)) * (MathF.PI / 4);
            p = from + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d.Length();
        }
        return p;
    }

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        Focus();
        var point = e.GetPosition(this);
        lastPointer = point;
        var props = e.GetCurrentPoint(this).Properties;
        if (props.IsRightButtonPressed)
        {
            CancelDrawing();
            return;
        }
        if (props.IsMiddleButtonPressed)
        {
            panning = true;
            e.Pointer.Capture(this);
            return;
        }
        if (!props.IsLeftButtonPressed || vm is null)
            return;
        var raw = World(point);
        switch (vm.Editor.ActiveTool)
        {
            case PlanTool.Wall:
                if (
                    contourStart is { } start
                    && Vector2.Distance(raw, start) * zoom < 14
                    && lastVertex is { } last
                    && Vector2.Distance(last, start) > 50
                )
                {
                    FinishDrawing();
                    vm.Status = "Контур замкнут. Площадь рассчитана.";
                    break;
                }
                var p = WallSnap(raw);
                if (lastVertex is { } vertex)
                    vm.AddWall(vertex, p);
                else
                    contourStart = p;
                lastVertex = p;
                preview = p;
                vm.Status =
                    "Укажите следующий угол. Enter — замкнуть; Esc или правая кнопка — закончить цепочку.";
                break;
            case PlanTool.Door:
            case PlanTool.Window:
                if (vm.HitWall(raw) is { } wall)
                    vm.AddOpening(wall, raw, vm.Editor.ActiveTool == PlanTool.Door);
                else
                    vm.Status = "Нажмите на свободный участок стены.";
                break;
            case PlanTool.Furniture:
                vm.PlaceFurniture(GridSnap(raw));
                break;
            default:
                dragged = vm.HitFurniture(raw);
                var id = dragged?.Id ?? vm.HitOpening(raw)?.Id ?? vm.HitWall(raw)?.Id;
                vm.Select(id);
                if (dragged is not null)
                {
                    dragStart = dragged.Position;
                    dragOffset = dragged.Position - raw;
                    vm.BeginFurnitureMove();
                    e.Pointer.Capture(this);
                }
                break;
        }
        InvalidateVisual();
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        if (panning)
        {
            var d = p - lastPointer;
            pan += new Vector2((float)d.X, (float)d.Y);
            lastPointer = p;
            InvalidateVisual();
            return;
        }
        lastPointer = p;
        if (dragged is not null)
        {
            vm?.MoveFurniture(dragged, GridSnap(World(p) + dragOffset));
            return;
        }
        if (lastVertex is not null)
        {
            preview = WallSnap(World(p));
            InvalidateVisual();
        }
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        panning = false;
        if (dragged is not null)
            vm?.CommitFurnitureMove(dragged, dragStart);
        dragged = null;
        e.Pointer.Capture(null);
    }

    private void Wheel(object? sender, PointerWheelEventArgs e)
    {
        var mouse = e.GetPosition(this);
        var before = World(mouse);
        zoom = Math.Clamp(zoom * MathF.Pow(1.12f, (float)e.Delta.Y), .015f, .8f);
        var after = World(mouse);
        pan += (after - before) * zoom;
        InvalidateVisual();
        e.Handled = true;
    }

    private void KeyPressed(object? sender, KeyEventArgs e)
    {
        if (vm is null)
            return;
        if (e.Key == Key.Escape)
        {
            CancelDrawing();
            vm.Select(null);
            e.Handled = true;
        }
        if (e.Key == Key.Enter && lastVertex is not null)
        {
            FinishDrawing();
            e.Handled = true;
        }
        if (e.Key == Key.Delete)
        {
            vm.DeleteSelectionCommand.Execute(null);
            e.Handled = true;
        }
        if (e.Key == Key.R)
        {
            vm.RotateSelectionCommand.Execute(null);
            e.Handled = true;
        }
        if (e.Key == Key.F)
        {
            Fit();
            e.Handled = true;
        }
        var step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 10 : 100;
        var delta = e.Key switch
        {
            Key.Left => new Vector2(-step, 0),
            Key.Right => new Vector2(step, 0),
            Key.Up => new Vector2(0, -step),
            Key.Down => new Vector2(0, step),
            _ => Vector2.Zero,
        };
        if (delta != Vector2.Zero)
        {
            vm.NudgeSelection(delta);
            e.Handled = true;
        }
        if (e.KeyModifiers == KeyModifiers.None)
        {
            var tool = e.Key switch
            {
                Key.D1 => PlanTool.Select,
                Key.D2 => PlanTool.Wall,
                Key.D3 => PlanTool.Door,
                Key.D4 => PlanTool.Window,
                Key.D5 => PlanTool.Furniture,
                _ => (PlanTool?)null,
            };
            if (tool is { } value)
            {
                vm.SetTool(value);
                e.Handled = true;
            }
        }
    }
}
