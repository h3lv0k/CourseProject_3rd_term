# 02. Архитектура доменной модели (Тактический симулятор трафика)

## 1. Перечисления (`Domain/Enums/`)
- `CellType.cs`: `Empty` (здание/стена), `Road` (дорога), `Start` (точка А), `Finish` (точка Б).
- `Direction.cs`: `Up`, `Down`, `Left`, `Right`.
- `GameStatus.cs`: `Editing`, `Ready`, `Running`, `Paused`, `Victory`, `Defeat`.

## 2. Структуры (`Domain/Structs/`)
- `GridPoint.cs` (`public struct GridPoint : IEquatable<GridPoint>`):
  - Свойства: `int X`, `int Y`.
  - Методы: `CalculateManhattanDistance(GridPoint other)`, `GetAdjacent(Direction dir)`, переопределение `Equals`, `GetHashCode`, операторов `==` и `!=`.
- `MissionStats.cs` (`public struct MissionStats : IEntity`):
  - Свойства: `Guid Id`, `string LevelId`, `string LevelTitle`, `int TicksElapsed`, `int SwitchesUsed`, `string Rank`, `DateTime CompletedAt`.

## 3. Иерархия транспортных средств (`Domain/Vehicles/`)
Базовый класс должен быть размечен атрибутами полиморфной JSON-сериализации:
`[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]`
`[JsonDerivedType(typeof(TargetVehicle), "target")]`
`[JsonDerivedType(typeof(PatrolEnemy), "patrol")]`
`[JsonDerivedType(typeof(InterceptorEnemy), "interceptor")]`

- `Vehicle.cs` (`public abstract class Vehicle`):
  - Инкапсуляция через приватные поля и публичные свойства: `Guid Id`, `string Name`, `GridPoint Position`, `Direction CurrentDirection`, `int BaseMoveIntervalTicks` (базовая скорость: 2 тика), `int TicksSinceLastMove`.
  - Виртуальный метод: `public virtual int GetEffectiveMoveInterval(GameGrid grid, GridPoint targetPos)` — по умолчанию возвращает `BaseMoveIntervalTicks`.
  - Виртуальный метод: `public virtual GridPoint? DecideNextStep(GameGrid grid, IReadOnlyList<TrafficDevice> devices, IReadOnlySet<GridPoint> occupiedByOtherEnemies, GridPoint targetPos)` — проверяет таймер скорости, вызывает `CalculateNextStep(...)` и проверяет, не занята ли целевая клетка другим врагом или блокирующим устройством.
  - Абстрактный метод: `protected abstract GridPoint? CalculateNextStep(GameGrid grid, IReadOnlyList<TrafficDevice> devices, GridPoint targetPos);`
  - Метод копирования для запуска сессии: `public abstract Vehicle Clone();`

- `TargetVehicle.cs` (`public class TargetVehicle : Vehicle`):
  - Машина игрока (цель), едущая от точки `Start` к точке `Finish`.
  - В `CalculateNextStep` строит кратчайший маршрут по дорогам (алгоритм BFS) до `Finish` **без учёта светофоров/барьеров** (ориентируется только на топологию дорог).
  - Если на следующей клетке маршрута стоит устройство с `device.CanPass(this) == false` — машина **останавливается и ждёт**, пока игрок не откроет проезд.

- `PatrolEnemy.cs` (`public class PatrolEnemy : Vehicle`):
  - Патрульная машина. В редакторе задаётся только точка спавна и начальное направление `CurrentDirection`.
  - В `CalculateNextStep` движется по прямой в направлении `CurrentDirection`, пока следующая клетка является дорогой (`IsRoad`). Если впереди тупик или стена — разворачивается на 180° (или выбирает единственный доступный поворот, если стоит в тупике) и едет обратно.
  - Подчиняется светофорам и барьерам: если впереди `device.CanPass(this) == false` — **останавливается и ждёт**.

- `InterceptorEnemy.cs` (`public class InterceptorEnemy : Vehicle`):
  - Преследователь-перехватчик.
  - В `CalculateNextStep` строит кратчайший путь (BFS) до текущей позиции `TargetVehicle`, передавая в поиск пути все клетки с активными блокирующими устройствами (`!device.CanPass(this)`) как **непроходимые стены**. За счёт этого перехватчик автоматически объезжает закрытые светофоры и барьеры по соседним улицам; останавливается только если заблокированы все пути.
  - Переопределяет `DecideNextStep` (собирает текущее множество закрытых устройств перед расчётом скорости) и `GetEffectiveMoveInterval`: проверяет прямую видимость (`HasLineOfSight`) до `TargetVehicle` по вертикали или горизонтали без стен и закрытых барьеров между ними. Если цель на линии огня — скорость удваивается (`return 1;`), иначе возвращает `BaseMoveIntervalTicks` (`2`).

## 4. Иерархия устройств управления трафиком (`Domain/Devices/`)
Разметка атрибутами полиморфной JSON-сериализации:
`[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]`
`[JsonDerivedType(typeof(TrafficLight), "light")]`
`[JsonDerivedType(typeof(RetractableBollard), "bollard")]`

- `TrafficDevice.cs` (`public abstract class TrafficDevice`):
  - Свойства: `Guid Id`, `GridPoint Position`, `bool IsBlocking`.
  - Виртуальный метод: `public virtual void Toggle()` — инвертирует `IsBlocking`.
  - Виртуальный метод: `public virtual void OnTick()` — вызывается движком на каждом тике.
  - Абстрактный метод: `public abstract bool CanPass(Vehicle vehicle);`
  - Метод копирования: `public abstract TrafficDevice Clone();`

- `TrafficLight.cs` (`public class TrafficLight : TrafficDevice`):
  - Светофор. `IsBlocking == false` (зелёный) — пропускает всех (`true`); `IsBlocking == true` (красный) — запрещает проезд всем (`false`).

- `RetractableBollard.cs` (`public class RetractableBollard : TrafficDevice`):
  - Выдвижной барьер (боллард).
  - Свойства: `int MaxActiveTicks = 6`, `int RemainingActiveTicks`, `int CooldownTicks = 4`, `int RemainingCooldownTicks`.
  - В `Toggle()`: если барьер опущен и `RemainingCooldownTicks == 0`, поднимает его (`IsBlocking = true`, `RemainingActiveTicks = MaxActiveTicks`). Если уже поднят — опускает досрочно и запускает перезарядку (`RemainingCooldownTicks = CooldownTicks`).
  - В `OnTick()`: уменьшает счётчик `RemainingActiveTicks`; при достижении `0` автоматически опускает барьер (`IsBlocking = false`) и запускает таймер перезарядки `RemainingCooldownTicks`.

## 5. Карта, уровень и исключения (`Domain/Levels/`, `Domain/Exceptions/`)
- `GameGrid.cs`: двумерная сетка `CellType[,] Cells` (12×12), методы `IsInside(GridPoint p)`, `IsRoad(GridPoint p)`, `HasLineOfSight(GridPoint a, GridPoint b, HashSet<GridPoint> blockedCells)` и алгоритм поиска пути `FindPathBfs(GridPoint from, GridPoint to, HashSet<GridPoint>? blockedCells = null)`.
- `GameLevel.cs` (реализует `IEntity`):
  - Свойства: `Guid Id`, `string Title`, `string Difficulty`, `int Width = 12`, `int Height = 12`, `int ParTicks = 30` (эталонное время для расчёта ранга), `List<int> FlatCells`, `GridPoint StartPoint`, `GridPoint FinishPoint`, `List<TrafficDevice> InitialDevices`, `List<Vehicle> InitialEnemies`.
  - Методы: `BuildGrid()` (преобразование `FlatCells` в `GameGrid`), `Validate()` (проверка уровня и определение `StartPoint`/`FinishPoint`) и `CreateRuntimeSession()`: возвращает новую сетку, новый экземпляр `TargetVehicle` на `StartPoint` и глубокие копии (`Clone()`) всех устройств и врагов, чтобы игровой заезд не изменял исходный шаблон уровня и поддерживал мгновенный рестарт.
- `LevelValidationException.cs` (`public class LevelValidationException : Exception`): выбрасывается методом `GameLevel.Validate()` при отсутствии названия миссии, нарушении размеров сетки, отсутствии или дублировании старта/финиша либо при отсутствии проходимого маршрута между ними (проверяется через `FindPathBfs`).

## 6. Хранилище данных и Generics (`Storage/`)
- `IEntity.cs`: интерфейс со свойством `Guid Id { get; set; }`.
- `IRepository<T>.cs` (`public interface IRepository<T> where T : IEntity`): методы `GetAllAsync()`, `AddAsync(T entity)`, `UpdateAsync(T entity, Func<T, bool> predicate)`, `DeleteAsync(Func<T, bool> predicate)`.
- `JsonFileRepository<T>.cs` (`public class JsonFileRepository<T> : IRepository<T> where T : IEntity`): потокобезопасное хранилище с использованием `SemaphoreSlim(1, 1)` и `System.Text.Json` (файлы `Data/levels.json` и `Data/records.json`).
- `DefaultLevelsSeeder.cs`: при первом запуске записывает 3 готовых сбалансированных уровня в `levels.json`, если хранилище пустое.