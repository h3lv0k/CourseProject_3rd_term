# ГЛАВА 2. ПРОЕКТИРОВАНИЕ, РЕАЛИЗАЦИЯ И ТЕСТИРОВАНИЕ ВЕБ-ПРИЛОЖЕНИЯ

## 2.1. Архитектура приложения и разделение на независимые слои

В соответствии с принципами модульного проектирования программных систем архитектура веб-приложения «Traffic Override» организована по многослойному принципу [6, 7]. Вся кодовая база размещена в каталоге `Code/` и логически разделена на четыре независимых слоя, каждый из которых отвечает за строго определённую область ответственности:

1. **Слой доменной модели (`Code/Domain`)** — ядро объектно-ориентированной системы. Содержит перечисления (`Enums`), базовые структуры (`Structs`), пользовательские исключения (`Exceptions`), иерархии транспортных средств (`Vehicles`) и устройств управления трафиком (`Devices`), а также модели игровой сетки и уровня (`Levels`). Доменный слой полностью изолирован от веб-фреймворка ASP.NET Core Blazor и от деталей файлового ввода-вывода: он зависит исключительно от интерфейса идентификации сущности `IEntity` и стандартных библиотек .NET (в том числе атрибутов полиморфной сериализации `System.Text.Json`).
2. **Слой постоянного хранения данных (`Code/Storage`)** — подсистема персистентности. Включает базовый контракт сущности `IEntity`, обобщённый интерфейс репозитория `IRepository<T>`, его файловую JSON-реализацию `JsonFileRepository<T>`, а также статический класс `DefaultLevelsSeeder`, обеспечивающий начальное заполнение хранилища при первом запуске приложения.
3. **Сервисный слой (`Code/Services`)** — прикладная логика оркестрации симуляции, представленная классом `SimulationEngine`. Данный слой связывает доменную модель со слоем хранения данных: управляет жизненным циклом игровой сессии, последовательностью игровых тиков, обнаружением коллизий, подсчётом итогового ранга и сохранением статистики победных заездов через интерфейс `IRepository<MissionStats>`.
4. **Слой визуального представления (`Code/Visual`)** — пользовательский веб-интерфейс на базе компонентов ASP.NET Core Blazor (`App.razor`, `Routes.razor`, `MainLayout.razor`, страницы `Home.razor`, `PlayLevel.razor`, `LevelEditor.razor`) и таблицы стилей `wwwroot/css/app.css`. Компоненты визуального слоя делегируют бизнес-логику сервису `SimulationEngine` и репозиториям, ограничиваясь отображением состояния, обработкой действий пользователя и управлением асинхронным циклом обновления экрана.

Наглядная схема распределения слоёв и направлений зависимостей между ними представлена на рисунке 1.

```mermaid
flowchart TD
    Visual["Слой представления (Code/Visual: Home, PlayLevel, LevelEditor)"]
    Services["Сервисный слой (Code/Services: SimulationEngine)"]
    Storage["Слой хранения (Code/Storage: IEntity, IRepository, JsonFileRepository)"]
    Domain["Доменный слой (Code/Domain: Vehicle, TrafficDevice, GameGrid, GameLevel)"]
    DataFiles[("Файловое хранилище JSON (Data/levels.json, Data/records.json)")]

    Visual -->|"Вызов команд и чтение состояния"| Services
    Visual -->|"CRUD-операции с уровнями и рекордами"| Storage
    Services -->|"Оркестрация сущностей и шагов симуляции"| Domain
    Services -->|"Сохранение MissionStats при победе"| Storage
    Storage -->|"Сериализация и десериализация"| Domain
    Storage -->|"Чтение и запись JSON"| DataFiles
```

Рисунок 1 — Многослойная архитектура приложения «Traffic Override»

Связывание слоёв выполняется в точке входа `Program.cs` с помощью встроенного механизма внедрения зависимостей платформы .NET [6]. Репозитории `IRepository<GameLevel>` и `IRepository<MissionStats>` регистрируются с временем жизни `Singleton`, чтобы все пользовательские запросы обращались к единым экземплярам файловых хранилищ с согласованным доступом к `Data/levels.json` и `Data/records.json`. Игровой движок `SimulationEngine` регистрируется с временем жизни `Scoped`, что гарантирует наличие изолированной игровой сессии для каждой открытой вкладки браузера. Такое разделение позволяет при необходимости заменить файловое JSON-хранилище на реляционную базу данных без изменения кода доменного и сервисного слоёв.

---

## 2.2. Проектирование доменной модели: перечисления, структуры и исключения

Фундамент доменной модели образуют типы значений (перечисления и структуры) и специализированный класс исключений, обеспечивающие строгую типизацию координат, направлений, состояний игры и ошибок валидации. В соответствии с правилом организации исходного кода проекта каждый публичный тип размещён в отдельном файле с совпадающим именем.

### Перечисления (`Code/Domain/Enums`)

Использование перечислений вместо числовых или строковых констант повышает читаемость кода и исключает передачу недопустимых значений на этапе компиляции [3]:

1. **`CellType`** (`CellType.cs`) — определяет семантический тип клетки двумерной карты:
   * `Empty = 0` — непроходимая клетка (здание, стена, препятствие);
   * `Road = 1` — проезжая часть дороги, доступная для движения транспорта и установки устройств регулирования;
   * `Start = 2` — стартовая позиция целевого автомобиля игрока (точка А);
   * `Finish = 3` — финишная позиция, достижение которой завершает миссию победой (точка Б).
2. **`Direction`** (`Direction.cs`) — задаёт четыре ортогональных направления перемещения по сетке: `Up = 0` (уменьшение `Y`), `Down = 1` (увеличение `Y`), `Left = 2` (уменьшение `X`) и `Right = 3` (увеличение `X`).
3. **`GameStatus`** (`GameStatus.cs`) — описывает конечный автомат состояний игровой сессии:
   * `Editing = 0` — режим конструктора карты;
   * `Ready = 1` — уровень загружен в движок и готов к старту;
   * `Running = 2` — активен автоматический цикл игровых тиков;
   * `Paused = 3` — симуляция приостановлена (доступен пошаговый режим);
   * `Victory = 4` — цель достигла точки финиша;
   * `Defeat = 5` — цель перехвачена машиной противника.

### Структуры данных (`Code/Domain/Structs`)

Для представления компактных объектов-значений в доменном слое спроектированы две структуры (`struct`) [2, 3]:

1. **`GridPoint`** (`GridPoint.cs`, реализует `IEquatable<GridPoint>`) — представляет дискретную координату клетки на двумерной сетке с публичными свойствами `X` (столбец) и `Y` (строка). Структура инкапсулирует геометрические операции предметной области:
   * `CalculateManhattanDistance(GridPoint other)` — вычисляет манхэттенское расстояние $|X_1 - X_2| + |Y_1 - Y_2|$ между двумя клетками;
   * `GetAdjacent(Direction dir)` — возвращает соседнюю координату сетки в направлении `dir`, выбрасывая `ArgumentOutOfRangeException` при некорректном значении перечисления;
   * переопределённые методы `Equals`, `GetHashCode`, `ToString` и операторы сравнения `==` и `!=`, обеспечивающие корректную работу координат в словарях и множествах `HashSet<GridPoint>` при поиске пути и проверке занятости клеток.
2. **`MissionStats`** (`MissionStats.cs`, реализует интерфейс `IEntity`) — фиксирует итоговую статистику успешно пройденной миссии для таблицы рекордов. Структура содержит следующие свойства:
   * `Guid Id` — уникальный идентификатор записи (требуется контрактом `IEntity`);
   * `string LevelId` и `string LevelTitle` — строковый идентификатор и название пройденной миссии;
   * `int TicksElapsed` — количество тиков, затраченных на маршрут;
   * `int SwitchesUsed` — число переключений светофоров и барьеров игроком;
   * `string Rank` — присвоенный ранг (`"S"`, `"A"` или `"B"`);
   * `DateTime CompletedAt` — отметка времени завершения в формате UTC.

### Пользовательское исключение (`Code/Domain/Exceptions`)

Для отделения ошибок нарушенной целостности проектируемых уровней от системных сбоев платформы создан класс **`LevelValidationException`** (`LevelValidationException.cs`), унаследованный от стандартного класса `Exception` [2]. В нём реализованы три стандартных конструктора: без параметров, с текстовым сообщением об ошибке и с передачей внутреннего исключения (`innerException`). Данное исключение генерируется методом `GameLevel.Validate()` в следующих ситуациях:
* отсутствует название миссии;
* размеры сетки не соответствуют длине плоского списка клеток `FlatCells`;
* на карте отсутствует точка старта (А) или их больше одной;
* на карте отсутствует точка финиша (Б) или их больше одной;
* между точкой старта и точкой финиша не существует ни одного проходимого маршрута по дорогам.

Выделение специализированного типа исключения позволяет компоненту редактора `LevelEditor.razor` перехватывать в блоке `try-catch` именно ошибки валидации карты (`catch (LevelValidationException ex)`), выводя пользователю точное пояснение, не маскируя при этом непредвиденные ошибки ввода-вывода.

---

## 2.3. Проектирование иерархий классов и полиморфизма

Центральным элементом объектно-ориентированной архитектуры приложения выступают две полиморфные иерархии доменных классов: транспортные средства и устройства управления дорожным трафиком. Обе иерархии спроектированы на базе абстрактных классов с использованием механизма виртуальных и переопределённых методов, а также размечены атрибутами `[JsonPolymorphic]` и `[JsonDerivedType]` из пространства имён `System.Text.Json.Serialization` для сохранения конкретного подтипа при сериализации в JSON [10].

### Иерархия транспортных средств (`Code/Domain/Vehicles`)

Абстрактный базовый класс **`Vehicle`** (`Vehicle.cs`) инкапсулирует общие атрибуты и базовый жизненный цикл шага любой машины на сетке:
* **Приватные поля и публичные свойства (инкапсуляция):** поля `_id`, `_name`, `_position`, `_currentDirection`, `_baseMoveIntervalTicks` (по умолчанию `2`) и `_ticksSinceLastMove` доступны через свойства `Id`, `Name`, `Position`, `CurrentDirection`, `BaseMoveIntervalTicks` и `TicksSinceLastMove`. В сеттерах `BaseMoveIntervalTicks` и `TicksSinceLastMove` выполняется защита инвариантов (интервал движения всегда не меньше `1`, счётчик тиков не может быть отрицательным).
* **Атрибуты полиморфной сериализации:** класс помечен дискриминатором типа `"$type"` и тремя производными типами: `"target"` (`TargetVehicle`), `"patrol"` (`PatrolEnemy`), `"interceptor"` (`InterceptorEnemy`).
* **Шаблонный алгоритм хода (`DecideNextStep`):** виртуальный метод `DecideNextStep(GameGrid grid, IReadOnlyList<TrafficDevice> devices, IReadOnlySet<GridPoint> occupiedByOtherEnemies, GridPoint targetPos)` реализует общую последовательность действий на тике: увеличивает `TicksSinceLastMove`, запрашивает актуальную скорость через виртуальный метод `GetEffectiveMoveInterval(...)`, проверяет готовность к шагу, вызывает абстрактный метод `CalculateNextStep(...)` для выбора желаемой клетки, проверяет проходимость дороги, отсутствие на клетке другого врага и разрешение проезда у устройств трафика (`IsBlockedByDevice`), после чего обновляет направление и позицию машины.
* **Контракт абстрактных методов:** метод `protected abstract GridPoint? CalculateNextStep(...)` делегирует выбор целевой клетки конкретным наследникам, а `public abstract Vehicle Clone()` обеспечивает глубокое копирование объекта при создании игровой сессии. Вспомогательный защищённый метод `CopyBaseStateTo<T>(T target) where T : Vehicle` позволяет наследникам избежать дублирования кода копирования общих полей.

От базового класса `Vehicle` наследуются три конкретных класса, демонстрирующих различное тактическое поведение:

1. **`TargetVehicle`** (`TargetVehicle.cs`) — целевой автомобиль игрока. Переопределяет `CalculateNextStep(...)`, вызывая поиск кратчайшего пути `grid.FindPathBfs(Position, targetPos)` исключительно по дорожным клеткам без учёта закрытых устройств трафика. Если на следующей клетке маршрута установлен красный светофор или поднятый барьер, проверка `IsBlockedByDevice` в базовом классе `Vehicle` останавливает автомобиль до открытия проезда.
2. **`PatrolEnemy`** (`PatrolEnemy.cs`) — патрульный автомобиль противника. В методе `CalculateNextStep(...)` движется прямолинейно в направлении `CurrentDirection`. При достижении границы дороги или стены патруль проверяет противоположное направление (разворот на 180° с помощью закрытого метода `GetOppositeDirection`), а в угловом тупике выбирает доступный перпендикулярный поворот (`GetPerpendicularDirections`). Перед закрытыми светофорами и барьерами патруль останавливается.
3. **`InterceptorEnemy`** (`InterceptorEnemy.cs`) — интеллектуальный перехватчик. Демонстрирует комплексное переопределение поведения базового класса:
   * переопределяет `DecideNextStep(...)`, предварительно собирая множество клеток с закрытыми устройствами `CollectBlockedCells(devices)` для передачи в расчёт видимости;
   * переопределяет `GetEffectiveMoveInterval(...)`: с помощью метода `grid.HasLineOfSight(...)` проверяет наличие прямой видимости до автомобиля игрока по горизонтали или вертикали без стен и закрытых устройств между ними; при прямой видимости интервал шага сокращается с `2` до `1` тика (скорость удваивается);
   * переопределяет `CalculateNextStep(...)`, передавая в `grid.FindPathBfs(Position, targetPos, blockedCells)` заблокированные устройства как непроходимые препятствия, благодаря чему перехватчик автоматически строит обходные маршруты по соседним улицам.

### Иерархия устройств управления трафиком (`Code/Domain/Devices`)

Абстрактный базовый класс **`TrafficDevice`** (`TrafficDevice.cs`) задаёт единый интерфейс для всех интерактивных ограничителей дорожного движения. В нём инкапсулированы поля `_id`, `_position`, `_isBlocking` и их публичные свойства `Id`, `Position`, `IsBlocking`. Класс размечен атрибутами полиморфной сериализации с дискриминатором `"$type"` для типов `"light"` (`TrafficLight`) и `"bollard"` (`RetractableBollard`) и определяет четыре полиморфных метода:
* `public virtual void Toggle()` — переключает состояние устройства (по умолчанию инвертирует `IsBlocking`);
* `public virtual void OnTick()` — обновляет внутренние таймеры на каждом тике симуляции;
* `public abstract bool CanPass(Vehicle vehicle)` — определяет, разрешён ли проезд конкретному транспортному средству;
* `public abstract TrafficDevice Clone()` — создаёт независимую копию устройства для запуска новой игровой сессии.

Наследники реализуют две принципиально разные игровые механики:

1. **`TrafficLight`** (`TrafficLight.cs`) — управляемый светофор. Наследует стандартную логику переключения `Toggle()` (зелёный / красный без таймеров), а в переопределённом методе `CanPass(Vehicle vehicle)` возвращает `!IsBlocking`, блокируя при красном сигнале любой транспорт.
2. **`RetractableBollard`** (`RetractableBollard.cs`) — выдвижной дорожный барьер (боллард) с ограниченным временем активности и периодом перезарядки. Инкапсулирует защищённые от некорректных значений свойства `MaxActiveTicks` (по умолчанию `6`), `RemainingActiveTicks`, `CooldownTicks` (по умолчанию `4`) и `RemainingCooldownTicks`. Переопределённый метод `Toggle()` разрешает подъём барьера только при нулевом остатке перезарядки (`RemainingCooldownTicks == 0`), устанавливая `RemainingActiveTicks = MaxActiveTicks`; повторный клик по поднятому барьеру досрочно опускает его и запускает перезарядку. Переопределённый метод `OnTick()` на каждом тике уменьшает счётчик активности поднятого барьера и при достижении нуля автоматически опускает его, запуская отсчёт `RemainingCooldownTicks`.

Сравнительная сводка полиморфного поведения всех классов обеих иерархий приведена в таблице 2.1.

Таблица 2.1 — Полиморфизм доменных классов транспортных средств и устройств трафика

| Базовый класс | Конкретный наследник | Стратегия маршрутизации / реакции | Особенности тикового поведения и скорости |
| :--- | :--- | :--- | :--- |
| `Vehicle` | `TargetVehicle` | BFS к точке финиша по топологии дорог без обхода устройств | Базовый интервал 2 тика; ждёт открытия перекрытого проезда |
| `Vehicle` | `PatrolEnemy` | Прямолинейное движение с разворотом на 180° или поворотом в тупике | Базовый интервал 2 тика; останавливается перед закрытым устройством |
| `Vehicle` | `InterceptorEnemy` | BFS к позиции игрока с обходом закрытых устройств как стен | Ускоряется до 1 тика на шаг при прямой видимости до цели |
| `TrafficDevice` | `TrafficLight` | Пропуск всех машин при `IsBlocking == false` | Состояние меняется только вручную по команде `Toggle()` |
| `TrafficDevice` | `RetractableBollard` | Пропуск всех машин при опущенном барьере | Удерживается до 6 тиков, затем автоматически опускается на 4 тика отката |

---

## 2.4. Проектирование контрактов хранения данных и структуры взаимодействия классов

Для обеспечения независимости бизнес-логики от физического способа хранения данных в слое `Code/Storage` спроектирована система интерфейсов и обобщённых классов [3, 7]:

* **Интерфейс `IEntity`** (`IEntity.cs`) определяет минимальный контракт идентифицируемой сущности, пригодной для сохранения в репозитории: свойство `Guid Id { get; set; }`. Данный интерфейс реализуют как класс `GameLevel`, так и структура `MissionStats`.
* **Обобщённый интерфейс `IRepository<T>`** (`IRepository.cs`) с ограничением типа `where T : IEntity` описывает полный набор асинхронных CRUD-операций:
  * `Task<List<T>> GetAllAsync()` — получение всех записей из хранилища;
  * `Task AddAsync(T entity)` — добавление новой записи;
  * `Task UpdateAsync(T entity, Func<T, bool> predicate)` — обновление записи, найденной по делегату-предикату;
  * `Task DeleteAsync(Func<T, bool> predicate)` — удаление всех записей, удовлетворяющих предикату.
* **Класс `JsonFileRepository<T>`** (`JsonFileRepository.cs`) реализует интерфейс `IRepository<T>` с использованием стандартного сериализатора `System.Text.Json` и примитива `SemaphoreSlim(1, 1)` для потокобезопасного неблокирующего файлового ввода-вывода [10]. Применение делегата `Func<T, bool>` позволяет вызывающему коду формулировать критерии поиска и удаления в виде кратких лямбда-выражений (например, `level => level.Id == levelId`).
* **Статический класс `DefaultLevelsSeeder`** (`DefaultLevelsSeeder.cs`) инкапсулирует метод `SeedAsync(IRepository<GameLevel> levelRepository)`, который проверяет наполненность хранилища при старте приложения и при отсутствии уровней создаёт и валидирует три стартовые миссии («Перекрёсток», «Кольцевая развязка», «Операция «Перехват»»).

Модель карты и уровня представлена парой классов из пространства имён `Code/Domain/Levels`:
* **`GameGrid`** (`GameGrid.cs`) — обёртка над двумерным массивом `CellType[,] _cells` (размер по умолчанию `DefaultSize = 12`), предоставляющая методы проверки границ (`IsInside`), проверки проезжей части (`IsRoad`), анализа прямой видимости (`HasLineOfSight`) и поиска кратчайшего пути (`FindPathBfs`).
* **`GameLevel`** (`GameLevel.cs`, реализует `IEntity`) — шаблон миссии, предназначенный для сериализации. Для совместимости с `System.Text.Json`, который не сериализует многомерные массивы вида `CellType[,]` напрямую, карта хранится в виде одномерного списка `List<int> FlatCells` и преобразуется в двумерную матрицу методом `BuildGrid()`. Метод `Validate()` контролирует корректность карты и выбрасывает `LevelValidationException` при нарушении правил. Метод `CreateRuntimeSession()` формирует изолированный кортеж с новой сеткой `GameGrid`, новым объектом `TargetVehicle` на старте и глубокими копиями всех устройств и врагов (вызывая полиморфный метод `Clone()`). Благодаря этому игровой заезд никогда не изменяет исходный шаблон миссии в репозитории.

Сервисный класс **`SimulationEngine`** (`Code/Services/SimulationEngine.cs`) координирует взаимодействие доменных объектов и слоя хранения. Он получает `IRepository<MissionStats>` через конструктор (внедрение зависимостей), хранит текущее состояние сессии (`Level`, `Grid`, `Player`, `Devices`, `Enemies`, `Status`, `CurrentTick`, `SwitchesUsed`, `LastRank`, `LastMissionStats`) и предоставляет публичные методы управления: `LoadLevel`, `Start`, `Pause`, `Restart`, `ToggleDevice`, `ToggleDeviceAt`, `StepTickAsync` и `CalculateRank`. Уведомление пользовательского интерфейса об изменении состояния `GameStatus` и координат объектов организовано без избыточных глобальных событий: страница `PlayLevel.razor` после выполнения шага симуляции в рамках `InvokeAsync(...)` считывает свойство `Engine.Status` и инициирует перерисовку компонента методом `StateHasChanged()`.

Полная диаграмма классов объектно-ориентированной архитектуры приложения представлена на рисунке 2.

```mermaid
classDiagram
    class IEntity {
        <<interface>>
        +Guid Id
    }

    class IRepository~T~ {
        <<interface>>
        +GetAllAsync() Task~List~T~~
        +AddAsync(T entity) Task
        +UpdateAsync(T entity, Func~T, bool~ predicate) Task
        +DeleteAsync(Func~T, bool~ predicate) Task
    }

    class JsonFileRepository~T~ {
        -string _filePath
        -SemaphoreSlim _semaphore
        +GetAllAsync() Task~List~T~~
        +AddAsync(T entity) Task
        +UpdateAsync(T entity, Func~T, bool~ predicate) Task
        +DeleteAsync(Func~T, bool~ predicate) Task
    }

    class GridPoint {
        <<struct>>
        +int X
        +int Y
        +CalculateManhattanDistance(GridPoint other) int
        +GetAdjacent(Direction dir) GridPoint
    }

    class MissionStats {
        <<struct>>
        +Guid Id
        +string LevelId
        +string LevelTitle
        +int TicksElapsed
        +int SwitchesUsed
        +string Rank
        +DateTime CompletedAt
    }

    class GameGrid {
        +int Width
        +int Height
        +CellType[,] Cells
        +IsInside(GridPoint p) bool
        +IsRoad(GridPoint p) bool
        +HasLineOfSight(GridPoint a, GridPoint b, HashSet~GridPoint~ blockedCells) bool
        +FindPathBfs(GridPoint from, GridPoint to, HashSet~GridPoint~ blockedCells) List~GridPoint~
    }

    class GameLevel {
        +Guid Id
        +string Title
        +string Difficulty
        +int ParTicks
        +List~int~ FlatCells
        +GridPoint StartPoint
        +GridPoint FinishPoint
        +List~TrafficDevice~ InitialDevices
        +List~Vehicle~ InitialEnemies
        +BuildGrid() GameGrid
        +Validate() void
        +CreateRuntimeSession() tuple
    }

    class LevelValidationException {
        +LevelValidationException(string message)
    }

    class Vehicle {
        <<abstract>>
        +Guid Id
        +string Name
        +GridPoint Position
        +Direction CurrentDirection
        +int BaseMoveIntervalTicks
        +GetEffectiveMoveInterval(GameGrid grid, GridPoint targetPos) int
        +DecideNextStep(...) GridPoint?
        #CalculateNextStep(...)* GridPoint?
        +Clone()* Vehicle
    }

    class TargetVehicle {
        #CalculateNextStep(...) GridPoint?
        +Clone() Vehicle
    }

    class PatrolEnemy {
        #CalculateNextStep(...) GridPoint?
        +Clone() Vehicle
    }

    class InterceptorEnemy {
        +DecideNextStep(...) GridPoint?
        +GetEffectiveMoveInterval(GameGrid grid, GridPoint targetPos) int
        #CalculateNextStep(...) GridPoint?
        +Clone() Vehicle
    }

    class TrafficDevice {
        <<abstract>>
        +Guid Id
        +GridPoint Position
        +bool IsBlocking
        +Toggle() void
        +OnTick() void
        +CanPass(Vehicle vehicle)* bool
        +Clone()* TrafficDevice
    }

    class TrafficLight {
        +CanPass(Vehicle vehicle) bool
        +Clone() TrafficDevice
    }

    class RetractableBollard {
        +int MaxActiveTicks
        +int RemainingActiveTicks
        +int CooldownTicks
        +int RemainingCooldownTicks
        +Toggle() void
        +OnTick() void
        +CanPass(Vehicle vehicle) bool
        +Clone() TrafficDevice
    }

    class SimulationEngine {
        +GameLevel? Level
        +GameGrid? Grid
        +TargetVehicle? Player
        +List~TrafficDevice~ Devices
        +List~Vehicle~ Enemies
        +GameStatus Status
        +int CurrentTick
        +int SwitchesUsed
        +LoadLevel(GameLevel level) void
        +ToggleDevice(TrafficDevice device) bool
        +StepTickAsync() Task
        +CalculateRank() string
    }

    IEntity <|.. GameLevel
    IEntity <|.. MissionStats
    IRepository~T~ <|.. JsonFileRepository~T~
    Vehicle <|-- TargetVehicle
    Vehicle <|-- PatrolEnemy
    Vehicle <|-- InterceptorEnemy
    TrafficDevice <|-- TrafficLight
    TrafficDevice <|-- RetractableBollard
    GameLevel *-- TrafficDevice : InitialDevices
    GameLevel *-- Vehicle : InitialEnemies
    GameLevel ..> GameGrid : BuildGrid()
    GameLevel ..> LevelValidationException : throws
    SimulationEngine o-- GameLevel
    SimulationEngine o-- GameGrid
    SimulationEngine o-- TargetVehicle
    SimulationEngine o-- TrafficDevice
    SimulationEngine o-- Vehicle
    SimulationEngine --> IRepository~MissionStats~
```

Рисунок 2 — Диаграмма классов объектно-ориентированной модели приложения «Traffic Override»

Взаимодействие между компонентами системы в ходе игрового цикла иллюстрируется диаграммой последовательности на рисунке 3. На каждом игровом тике движок `SimulationEngine` полиморфно обновляет таймеры всех устройств, вычисляет шаг автомобиля игрока к точке финиша и последовательно перемещает машины противников с проверкой условий перехвата. При достижении финиша результат оформляется в структуру `MissionStats` и передаётся в репозиторий `IRepository<MissionStats>` для сохранения на диск.

```mermaid
sequenceDiagram
    participant UI as PlayLevel (Blazor)
    participant Engine as SimulationEngine
    participant Devices as TrafficDevice[]
    participant Player as TargetVehicle
    participant Enemies as Vehicle[]
    participant Repo as IRepository<MissionStats>

    UI->>Engine: StepTickAsync()
    Engine->>Devices: OnTick()
    Engine->>Player: DecideNextStep(Grid, Devices, empty, FinishPoint)
    alt Player.Position == FinishPoint
        Engine->>Engine: Status = Victory, CalculateRank()
        Engine->>Repo: AddAsync(MissionStats)
    else Игра продолжается
        loop Для каждого enemy в Enemies
            Engine->>Enemies: DecideNextStep(Grid, Devices, occupied, Player.Position)
            alt Прямая или встречная (swap) коллизия
                Engine->>Engine: Status = Defeat
            end
        end
    end
    Engine-->>UI: Обновление свойств Status, CurrentTick, позиций
    UI->>UI: StateHasChanged()
```

Рисунок 3 — Диаграмма последовательности выполнения одного игрового тика симуляции

Спроектированная архитектура обеспечивает чёткое разграничение доменной логики, хранения данных и пользовательского интерфейса, полностью реализует требования дисциплины по применению абстракций, наследования, полиморфизма, обобщений и обработки исключений и служит надёжной основой для программной реализации.
