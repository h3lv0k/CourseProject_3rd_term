# 02. Архитектура доменной модели (Тактический симулятор трафика)

## 1. Перечисления (`Domain/Enums/`)
- `CellType.cs`: `Empty` (препятствие/здание), `Road` (дорога), `Start` (точка А), `Finish` (точка Б).
- `VehicleRole.cs`: `Target` (машина игрока), `Patrol` (патруль), `Interceptor` (перехватчик).
- `GameStatus.cs`: `Editing`, `Ready`, `Running`, `Paused`, `Victory`, `Defeat`.

## 2. Структуры (`Domain/Structs/`)
- `GridPoint.cs` (`public struct GridPoint : IEquatable<GridPoint>`):
  - Свойства: `int X`, `int Y`.
  - Методы: `CalculateManhattanDistance(GridPoint other)`, переопределение `Equals`, `GetHashCode`, операторов `==` и `!=`.
- `MissionStats.cs` (`public struct MissionStats`):
  - Свойства: `string LevelId`, `string LevelTitle`, `int TicksElapsed`, `int SwitchesUsed`, `string Rank`, `DateTime CompletedAt`.

## 3. Иерархия транспортных средств (`Domain/Vehicles/`)
- `Vehicle.cs` (`public abstract class Vehicle`):
  - Поля и свойства (инкапсуляция): `Guid Id`, `string Name`, `GridPoint Position`, `int MoveIntervalTicks` (скорость: раз в сколько тиков ходит), `int TicksSinceLastMove`.
  - Виртуальный метод: `public virtual bool TryStep(GameGrid grid, IReadOnlyList<TrafficDevice> devices, GridPoint target)` — проверяет таймер скорости, вызывает `CalculateNextStep`, проверяет отсутствие блокирующих устройств на следующей клетке и обновляет `Position`.
  - Абстрактный метод: `public abstract GridPoint CalculateNextStep(GameGrid grid, IReadOnlyList<TrafficDevice> devices, GridPoint target);`
- `TargetVehicle.cs` (`public class TargetVehicle : Vehicle`):
  - Машина, которую игрок ведёт от точки А к точке Б.
  - В `CalculateNextStep` использует алгоритм поиска в ширину (BFS) до точки `Finish`, обходя клетки `Empty` и заблокированные устройства (`!device.CanPass(this)`). Если путь временно перекрыт светофором или барьером — остаётся на месте.
- `PatrolEnemy.cs` (`public class PatrolEnemy : Vehicle`):
  - Патрульная машина, движущаяся по заданному списку путевых точек (`List<GridPoint> Waypoints`) в прямом и обратном направлении.
- `InterceptorEnemy.cs` (`public class InterceptorEnemy : Vehicle`):
  - Преследователь. На каждом шаге строит кратчайший путь (BFS) до текущей позиции `TargetVehicle`, учитывая закрытые светофоры и выдвижные барьеры.

## 4. Иерархия устройств управления трафиком (`Domain/Devices/`)
- `TrafficDevice.cs` (`public abstract class TrafficDevice`):
  - Свойства: `Guid Id`, `GridPoint Position`, `bool IsBlocking`.
  - Виртуальный метод: `public virtual void Toggle()` — переключает состояние `IsBlocking`.
  - Виртуальный метод: `public virtual void OnTick()` — обновление состояния на каждом тике симуляции.
  - Абстрактный метод: `public abstract bool CanPass(Vehicle vehicle);`
- `TrafficLight.cs` (`public class TrafficLight : TrafficDevice`):
  - Светофор. Если `IsBlocking == true` (красный свет) — `CanPass` возвращает `false` для всех машин.
- `RetractableBollard.cs` (`public class RetractableBollard : TrafficDevice`):
  - Выдвижной дорожный барьер (боллард). При активации (`IsBlocking = true`) блокирует клетку на ограниченное число тиков (`MaxActiveTicks = 6`), после чего в `OnTick()` автоматически опускается и уходит на перезарядку (`CooldownTicks = 4`).

## 5. Модель карты, уровня и исключений (`Domain/Levels/`, `Domain/Exceptions/`)
- `GameGrid.cs`: двумерный массив `CellType[,] Cells` (размер 10x10 или 12x12), методы проверки границ `IsInside(GridPoint p)`, проверки проходимости `IsRoad(GridPoint p)`, поиска пути `FindPathBfs(GridPoint from, GridPoint to, HashSet<GridPoint> blockedCells)`.
- `GameLevel.cs`: `Guid Id`, `string Title`, `string Difficulty`, `int Width`, `int Height`, `List<int> FlatCells` (для удобной JSON-сериализации), `GridPoint StartPoint`, `GridPoint FinishPoint`, списки начальных устройств и врагов.
- `LevelValidationException.cs` (`public class LevelValidationException : Exception`): выбрасывается при попытке сохранить некорректный уровень (нет точки старта/финиша или отсутствует проходимый маршрут между А и Б).

## 6. Слой хранения данных с Generics (`Storage/`)
- `IEntity.cs`: интерфейс с `Guid Id { get; set; }`.
- `IRepository<T>.cs` (`public interface IRepository<T> where T : class, IEntity`): методы `GetAllAsync()`, `GetByIdAsync(Guid id)`, `AddAsync(T entity)`, `UpdateAsync(T entity)`, `DeleteAsync(Guid id)`.
- `JsonFileRepository<T>.cs` (`public class JsonFileRepository<T> : IRepository<T> where T : class, IEntity`): потокобезопасное сохранение и чтение коллекций в JSON-файлы.
- `DefaultLevelsSeeder.cs`: создаёт 3 встроенные миссии при первом запуске приложения, если файл уровней пуст.