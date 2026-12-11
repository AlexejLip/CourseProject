using System.Numerics;
using HomeBuilder.Application;
using HomeBuilder.Domain;
using HomeBuilder.Rendering;

namespace HomeBuilder.Presentation.ViewModels;

/// <summary>Состояние 3D-камеры, режима прогулки и растеризации кадра.</summary>
public sealed class ThreeDViewModel
{
    private PlanDocument? document;

    public SceneProjection? Projection { get; private set; }
    public Vector2 MapMin { get; private set; }
    public Vector2 MapMax { get; private set; }
    public float Yaw { get; private set; } = -.65f;
    public float Pitch { get; private set; } = .78f;
    public float Distance { get; private set; } = 8000;
    public Vector2 Pan { get; private set; }
    public bool FullWalls { get; private set; }
    public bool AllLevels { get; private set; }
    public bool IsWalking { get; private set; }
    public WalkNavigation? Navigation { get; private set; }
    public bool WalkPaused { get; private set; }
    public string WalkStatus { get; private set; } =
        "Прогулка: выберите комнату и нажмите «Гулять»";

    public event Action? Changed;
    public event Action? WalkChanged;

    public PlanDocument? Document
    {
        get => document;
        set
        {
            document = value;
            Rebuild();
        }
    }

    public void Rebuild()
    {
        Projection = new SceneProjection(
            document is null ? []
            : IsWalking ? InteriorSceneBuilder.BuildWalk(document)
            : AllLevels ? InteriorSceneBuilder.BuildBuilding(document, FullWalls)
            : InteriorSceneBuilder.Build(document, FullWalls)
        );
        MapMin = new(float.MaxValue);
        MapMax = new(float.MinValue);
        if (document is not null)
            foreach (var wall in document.Walls)
            {
                MapMin = Vector2.Min(MapMin, Vector2.Min(wall.Start, wall.End));
                MapMax = Vector2.Max(MapMax, Vector2.Max(wall.Start, wall.End));
            }
        Distance = Projection.FitDistance;
        Changed?.Invoke();
    }

    public void Reset()
    {
        if (IsWalking)
        {
            EnterRoom(Math.Max(0, Navigation?.RoomIndex ?? 0));
            return;
        }
        Yaw = -.65f;
        Pitch = .78f;
        Distance = Projection?.FitDistance ?? 8000;
        Pan = Vector2.Zero;
        Changed?.Invoke();
    }

    public void Top()
    {
        if (IsWalking)
            return;
        Pitch = 1.55f;
        Changed?.Invoke();
    }

    public void Orbit(float horizontal, float vertical)
    {
        Yaw += horizontal;
        Pitch = Math.Clamp(Pitch + vertical, .2f, 1.55f);
        Changed?.Invoke();
    }

    /// <summary>Сдвиг мыши в пикселях: осмотр в прогулке или вращение камеры.</summary>
    public void LookPixels(float dx, float dy)
    {
        if (IsWalking && Navigation is not null)
            Navigation.Look(dx * .005f, -dy * .005f);
        else
        {
            Yaw += dx * .008f;
            Pitch = Math.Clamp(Pitch + dy * .008f, .2f, 1.55f);
        }
        Changed?.Invoke();
    }

    public void PanBy(Vector2 delta)
    {
        Pan += delta;
        Changed?.Invoke();
    }

    public void Zoom(float wheelDelta)
    {
        if (IsWalking)
            return;
        Distance = Math.Clamp(Distance * MathF.Pow(.88f, wheelDelta), 1000, 200000);
        Changed?.Invoke();
    }

    public void SetFullWalls(bool value)
    {
        if (FullWalls == value)
            return;
        FullWalls = value;
        Rebuild();
    }

    public void SetAllLevels(bool value)
    {
        if (AllLevels == value)
            return;
        AllLevels = value;
        Rebuild();
    }

    public bool SetWalking(bool value, int roomIndex = 0)
    {
        if (value == IsWalking)
            return IsWalking;
        if (value)
        {
            if (document is null)
                return false;
            Navigation = new WalkNavigation(document);
            if (!Navigation.EnterRoom(roomIndex))
            {
                Navigation = null;
                WalkStatus =
                    "Нет свободного места для входа. Замкните комнату или освободите проход шириной от 360 мм.";
                WalkChanged?.Invoke();
                return false;
            }
            IsWalking = true;
            WalkPaused = false;
            UpdateWalkStatus();
        }
        else
        {
            IsWalking = false;
            Navigation = null;
            WalkStatus = "Режим обзора · для входа внутрь нажмите «Гулять»";
        }
        Rebuild();
        WalkChanged?.Invoke();
        return IsWalking;
    }

    public bool EnterRoom(int index)
    {
        if (Navigation is null || !Navigation.EnterRoom(index))
        {
            WalkStatus = "В этой комнате нет свободного места для входа.";
            WalkChanged?.Invoke();
            return false;
        }
        WalkPaused = false;
        UpdateWalkStatus();
        Changed?.Invoke();
        return true;
    }

    public void PauseWalking()
    {
        WalkPaused = true;
        Changed?.Invoke();
    }

    public void ResumeWalking() => WalkPaused = false;

    public void TickWalk(float seconds, float forward, float sideways, float turn, bool fast)
    {
        if (!IsWalking || Navigation is null || WalkPaused)
            return;
        if (turn != 0)
            Navigation.Look(turn * Math.Min(seconds, .1f) * 1.7f, 0);
        var moving = Navigation.Move(forward, sideways, seconds, fast);
        if (moving || turn != 0)
        {
            UpdateWalkStatus();
            Changed?.Invoke();
        }
    }

    public void UpdateWalkStatus()
    {
        var index = Navigation?.RoomIndex ?? -1;
        var room = index >= 0 ? document?.Rooms[index].Name : "Проход";
        var status = $"{room} · высота глаз 1,60 м · двери открыты · столкновения включены";
        if (status == WalkStatus)
            return;
        WalkStatus = status;
        WalkChanged?.Invoke();
    }

    /// <summary>Обновляет проекцию и растрирует кадр в чистый буфер пикселей.</summary>
    public RenderFrameBuffer Rasterize(int width, int height, bool fast, float panScale = 1)
    {
        if (Projection is null)
            throw new InvalidOperationException("Сначала откройте 3D-сцену.");
        if (IsWalking && Navigation is not null)
            Projection.UpdatePerspective(
                Navigation.Eye,
                Navigation.Yaw,
                Navigation.Pitch,
                width,
                height,
                fast
            );
        else
            Projection.Update(Yaw, Pitch, width, height, Distance, Pan * panScale, fast);
        var buffer = new RenderFrameBuffer(width, height);
        new DepthRasterizer(buffer).Render(Projection);
        return buffer;
    }
}
