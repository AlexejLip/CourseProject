# HomeBuilder — планировщик интерьера

Редактор планов помещений: каталог из 50 моделей мебели, материалы пола, двери и окна, автопланировка, до 20 этажей и объёмный 3D-просмотр с прогулкой от первого лица. Все размеры задаются в миллиметрах.

## Архитектура

Решение разложено на пять сборок. Все зависимости направлены строго внутрь, к `HomeBuilder.Domain`:

```
HomeBuilder.Presentation ──> HomeBuilder.Application ──> HomeBuilder.Domain
          │                          ▲                         ▲
          ├──> HomeBuilder.Rendering ────────────────────────┘
          └──> HomeBuilder.Infrastructure ──> HomeBuilder.Application
```

| Сборка | Ответственность |
|---|---|
| `HomeBuilder.Domain` | Сущности (`PlanDocument`, `PlanLevel`, `WallSegment`, `Room`, `FurnitureItem`), value objects, перечисления, контракты `IPlanRepository` / `ICatalogProvider`. Внешних зависимостей нет. |
| `HomeBuilder.Application` | Сценарии редактирования, `CommandHistory` (Undo/Redo), `RoomDetector`, `SmartLayout`, `CornerRounding`, `WalkNavigation`, `PlanDocumentService`. |
| `HomeBuilder.Rendering` | Чистый 3D-движок без UI: `InteriorSceneBuilder`, `MeshTriangulation`, `SceneProjection`, `DepthRasterizer`, `RenderFrameBuffer`. |
| `HomeBuilder.Infrastructure` | `JsonPlanRepository` (System.Text.Json), `FilePlanRecoveryStore`, `EmbeddedInteriorCatalog` с `catalog.json` как EmbeddedResource. |
| `HomeBuilder.Presentation` | Avalonia UI: XAML-окна, `Controls/`, ViewModels, DI-композиция в `App.axaml.cs`. |

Настройки сборки вынесены в `Directory.Build.props` (net8.0, Nullable, ImplicitUsings) и `Directory.Packages.props` (централизованные версии NuGet). Формат решение — `HomeBuilder.slnx`.

## Структура

```
HomeBuilder/
├── HomeBuilder.slnx                 # 8 проектов: 5 src + 3 tests
├── Directory.Build.props
├── Directory.Packages.props
├── .editorconfig
├── NuGet.Config
├── Dockerfile / docker-compose.yml # GUI в браузере через VNC
├── scripts/entrypoint.sh            # Xvfb + openbox + x11vnc + websockify
├── scripts/novnc-index.html         # страница noVNC
├── src/
│   ├── HomeBuilder.Domain/          # Entities, ValueObjects, Enums, Interfaces
│   ├── HomeBuilder.Application/     # Commands, Geometry, Layout, Navigation, Services, Abstractions
│   ├── HomeBuilder.Rendering/       # Geometry, Rasterization
│   ├── HomeBuilder.Infrastructure/  # Persistence, Recovery, Catalog
│   └── HomeBuilder.Presentation/    # App, Controls, ViewModels, Views, DependencyInjection
└── tests/
    ├── HomeBuilder.Domain.UnitTests/
    ├── HomeBuilder.Application.UnitTests/
    └── HomeBuilder.Rendering.IntegrationTests/
```

## Запуск

### Локально

Нужны .NET SDK 10 (для сборки) и runtime .NET 8 (для запуска, либо `DOTNET_ROLL_FORWARD=LatestMajor`):

```bash
dotnet build HomeBuilder.slnx
dotnet run --project src/HomeBuilder.Presentation
dotnet test HomeBuilder.slnx
```

### В Docker (GUI в браузере)

Контейнер поднимает Xvfb `1920x1080`, window manager openbox, x11vnc и noVNC; приложение запускается автоматически:

```bash
docker compose up -d --build
```

Откройте **http://localhost:6080** и нажмите **⛶ Fullscreen**. Переменные окружения: `X11_RESOLUTION` (разрешение виртуального экрана), `VNC_PORT` (порт noVNC, по умолчанию 6080), `START_APP=0` (не запускать приложение автоматически).

Внутри контейнера доступны сборка и тесты:

```bash
docker compose exec dev dotnet build HomeBuilder.slnx
docker compose exec dev dotnet test HomeBuilder.slnx
```

## Проверки

```
HomeBuilder.Domain.UnitTests           — геометрия, комнаты, валидация цвета (9)
HomeBuilder.Application.UnitTests      — сквозной workflow редактирования (1)
HomeBuilder.Rendering.IntegrationTests — Z-буфер, триангуляция, буфер кадра (6)
```

## Форматы файлов

- Проект сохраняется в `.homebuilder.json` (формат версии 4, все этажи). Старые файлы версий 1–3 открываются как одноэтажный проект; в диалоге открытия они тоже видны.
- `Ctrl+S` — сохранить, `Ctrl+Shift+S` — сохранить как, SVG экспортирует текущий этаж.
- Автокопия раз в 45 секунд при изменениях: `%LOCALAPPDATA%\HomeBuilder\Recovery\last-session.homebuilder.json`, восстанавливается через «Управление этажами → Восстановить автокопию».

## Основные клавиши

| Клавиши | Действие |
|---|---|
| `Ctrl+N` / `Ctrl+O` | Новый / открыть проект |
| `Ctrl+S` / `Ctrl+Shift+S` | Сохранить / сохранить как |
| `Ctrl+Z` / `Ctrl+Y` | Отмена / повтор |
| `1`–`5` | Выбор / стена / дверь / окно / мебель |
| `Enter` / `Esc` | Замкнуть цепочку стен / завершить рисование |
| `R`, `Ctrl+D`, `Delete` | Поворот мебели, копия, удаление |
| Стрелки / `Shift`+стрелки | Сдвиг на 100 / 10 мм |
| `F` | Вписать план |
| `F1` | Справка |

Подробное руководство по интерфейсу доступно в приложении по **F1**.

## Ограничения

Автопланировка помогает с компоновкой и проходами, но не проверяет строительные нормы — результат нужно оценить самостоятельно. Обзор этажей не проектирует лестницы, проёмы в перекрытиях и инженерные сети. Перемещение между этажами в режиме прогулки пока не реализовано.
