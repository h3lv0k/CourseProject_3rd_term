## 2.5. Реализация игрового движка, алгоритма поиска пути и обработки коллизий

Ядро тактической логики приложения реализовано в доменных классах `GameGrid`, `Vehicle` (и его наследниках), `TrafficDevice` (и его наследниках) и сервисном классе `SimulationEngine`. Вся симуляция протекает в дискретном времени — по игровым тактам (тикам), что гарантирует воспроизводимость результатов и возможность пошагового анализа обстановки.

### Алгоритм поиска кратчайшего пути (BFS) и проверка прямой видимости

Навигация целевого автомобиля игрока и перехватчика противника опирается на алгоритм поиска в ширину (Breadth-First Search, BFS), реализованный в методе `GameGrid.FindPathBfs` (`Code/Domain/Levels/GameGrid.cs`). Поскольку все переходы между соседними клетками дороги имеют одинаковую стоимость (1 клетка), поиск в ширину гарантированно находит кратчайший маршрут на невзвешенном графе за линейное время относительно числа вершин и рёбер сетки 12×12.

Ключевой особенностью реализации является необязательный параметр `HashSet<GridPoint>? blockedCells = null`. При вызове из `TargetVehicle.CalculateNextStep` данный параметр не передаётся, вследствие чего целевой автомобиль строит кратчайший путь строго по топологии дорог и останавливается перед красным светофором или поднятым барьером. При вызове из `InterceptorEnemy.CalculateNextStep` в `blockedCells` передаются координаты всех устройств, возвращающих `CanPass(this) == false`, благодаря чему перехватчик трактует перекрытые перекрёстки как непроходимые стены и автоматически перестраивает маршрут в обход. Фрагмент реализации метода `FindPathBfs` представлен в листинге 1.

Листинг 1 — Реализация алгоритма поиска пути в ширину в классе `GameGrid`
```csharp
public List<GridPoint> FindPathBfs(GridPoint from, GridPoint to, HashSet<GridPoint>? blockedCells = null)
{
    if (!IsRoad(from) || !IsRoad(to))
    {
        return new List<GridPoint>();
    }

    if (blockedCells != null && blockedCells.Contains(to))
    {
        return new List<GridPoint>();
    }

    if (from == to)
    {
        return new List<GridPoint> { from };
    }

    Queue<GridPoint> queue = new Queue<GridPoint>();
    Dictionary<GridPoint, GridPoint> parents = new Dictionary<GridPoint, GridPoint>();
    HashSet<GridPoint> visited = new HashSet<GridPoint>();

    Direction[] directions =
    {
        Direction.Up,
        Direction.Right,
        Direction.Down,
        Direction.Left
    };

    queue.Enqueue(from);
    visited.Add(from);

    while (queue.Count > 0)
    {
        GridPoint current = queue.Dequeue();

        foreach (Direction dir in directions)
        {
            GridPoint next = current.GetAdjacent(dir);

            if (!IsRoad(next) || visited.Contains(next))
            {
                continue;
            }

            if (blockedCells != null && blockedCells.Contains(next))
            {
                continue;
            }

            visited.Add(next);
            parents[next] = current;

            if (next == to)
            {
                return ReconstructPath(parents, from, to);
            }

            queue.Enqueue(next);
        }
    }

    return new List<GridPoint>();
}
```

Для тактического усиления перехватчика в классе `GameGrid` также реализован метод `HasLineOfSight(GridPoint a, GridPoint b, HashSet<GridPoint>? blockedCells = null)`. Метод проверяет, лежат ли обе точки на одной горизонтали (`a.Y == b.Y`) или вертикали (`a.X == b.X`), и последовательно сканирует промежуточные клетки. Если на отрезке отсутствуют стены (`!IsRoad(current)`) и заблокированные устройства, возвращается `true`. При обнаружении прямой видимости метод `InterceptorEnemy.GetEffectiveMoveInterval` возвращает интервал `1` вместо базовых `2` тиков, удваивая скорость преследователя.

### Полиморфный шаг транспортного средства и механика устройств

Общий жизненный цикл перемещения каждой машины инкапсулирован в методе `Vehicle.DecideNextStep` (`Code/Domain/Vehicles/Vehicle.cs`, листинг 2). Счётчик `TicksSinceLastMove` увеличивается на каждом тике; как только накопленное значение достигает `effectiveInterval`, вызывается полиморфный метод `CalculateNextStep`. Если следующая клетка является проезжей частью, не занята другим врагом и не перекрыта устройством управления трафиком, машина меняет направление, перемещается на новую клетку и обнуляет таймер. Если движение заблокировано, таймер фиксируется на значении `effectiveInterval`, чтобы машина продолжила движение на первом же тике после снятия преграды.

Листинг 2 — Шаблонный метод принятия решения о шаге в базовом классе `Vehicle`
```csharp
public virtual GridPoint? DecideNextStep(
    GameGrid grid,
    IReadOnlyList<TrafficDevice> devices,
    IReadOnlySet<GridPoint> occupiedByOtherEnemies,
    GridPoint targetPos)
{
    ArgumentNullException.ThrowIfNull(grid);
    ArgumentNullException.ThrowIfNull(devices);
    ArgumentNullException.ThrowIfNull(occupiedByOtherEnemies);

    TicksSinceLastMove++;
    int effectiveInterval = GetEffectiveMoveInterval(grid, targetPos);

    if (TicksSinceLastMove < effectiveInterval)
    {
        return null;
    }

    GridPoint? nextStep = CalculateNextStep(grid, devices, targetPos);
    if (!nextStep.HasValue)
    {
        TicksSinceLastMove = effectiveInterval;
        return null;
    }

    GridPoint candidate = nextStep.Value;

    if (!grid.IsRoad(candidate) || occupiedByOtherEnemies.Contains(candidate))
    {
        TicksSinceLastMove = effectiveInterval;
        return null;
    }

    if (IsBlockedByDevice(devices, candidate))
    {
        TicksSinceLastMove = effectiveInterval;
        return null;
    }

    UpdateDirection(Position, candidate);
    Position = candidate;
    TicksSinceLastMove = 0;
    return Position;
}
```

Особый интерес с точки зрения полиморфизма представляет класс `RetractableBollard` (`Code/Domain/Devices/RetractableBollard.cs`), приведённый в листинге 3. В отличие от светофора `TrafficLight`, который удерживает включённое состояние неограниченно долго, выдвижной барьер обладает ограниченным ресурсом удержания (`MaxActiveTicks = 6`) и обязательным периодом охлаждения (`CooldownTicks = 4`). Это исключает возможность бессрочной блокировки перехватчика и вынуждает диспетчера рассчитывать момент подъёма барьера.

Листинг 3 — Реализация переключения и тикового обновления таймеров в классе `RetractableBollard`
```csharp
public override void Toggle()
{
    if (!IsBlocking)
    {
        if (RemainingCooldownTicks == 0)
        {
            IsBlocking = true;
            RemainingActiveTicks = MaxActiveTicks;
        }

        return;
    }

    IsBlocking = false;
    RemainingActiveTicks = 0;
    RemainingCooldownTicks = CooldownTicks;
}

public override void OnTick()
{
    if (IsBlocking)
    {
        if (RemainingActiveTicks > 0)
        {
            RemainingActiveTicks--;
        }

        if (RemainingActiveTicks <= 0)
        {
            IsBlocking = false;
            RemainingActiveTicks = 0;
            RemainingCooldownTicks = CooldownTicks;
        }
    }
    else if (RemainingCooldownTicks > 0)
    {
        RemainingCooldownTicks--;
    }
}
```

### Игровой движок, обработка коллизий и расчёт ранга

Сервисный класс `SimulationEngine` (`Code/Services/SimulationEngine.cs`) управляет пошаговым выполнением заезда в методе `StepTickAsync()`. Порядок вычислений в рамках одного тика строго фиксирован (листинг 4):
1. Увеличение счётчика `CurrentTick` и полиморфное обновление всех устройств через `device.OnTick()`.
2. Сохранение предыдущей позиции целевого автомобиля (`prevPlayerPos`) и выполнение хода игрока к `Level.FinishPoint`.
3. Проверка условия победы (`Player.Position == Level.FinishPoint`). При достижении финиша статус переводится в `GameStatus.Victory`, вычисляется итоговый ранг (`S`, `A` или `B`), формируется структура `MissionStats` и выполняется её асинхронное сохранение в `IRepository<MissionStats>`.
4. Последовательное выполнение хода каждого противника с передачей множества `occupiedByOtherEnemies`, предотвращающего наложение вражеских машин на одну клетку.
5. Проверка двух видов коллизий: **прямой коллизии** (`enemy.Position == Player.Position`) и **встречной swap-коллизии** (`prevPlayerPos == enemy.Position && prevEnemyPos == Player.Position`). Необходимость проверки swap-коллизии обусловлена дискретностью сетки: если цель и противник стоят на соседних клетках узкой дороги и на одном тике одновременно меняются местами, они фактически сталкиваются лоб в лоб, хотя их итоговые координаты после тика различаются. При срабатывании любого из двух условий статус немедленно переводится в `GameStatus.Defeat`.

Листинг 4 — Выполнение одного игрового тика и оценка ранга в классе `SimulationEngine`
```csharp
public async Task StepTickAsync()
{
    if (Level == null || Grid == null || Player == null)
    {
        return;
    }

    if (Status is GameStatus.Victory or GameStatus.Defeat or GameStatus.Editing)
    {
        return;
    }

    if (Status == GameStatus.Ready)
    {
        Status = GameStatus.Paused;
    }

    CurrentTick++;

    foreach (TrafficDevice device in Devices)
    {
        device.OnTick();
    }

    GridPoint prevPlayerPos = Player.Position;
    Player.DecideNextStep(Grid, Devices, EmptyOccupiedSet, Level.FinishPoint);

    if (Player.Position == Level.FinishPoint)
    {
        Status = GameStatus.Victory;
        LastRank = CalculateRank();

        MissionStats stats = new MissionStats(
            Guid.NewGuid(),
            Level.Id.ToString(),
            Level.Title,
            CurrentTick,
            SwitchesUsed,
            LastRank,
            DateTime.UtcNow);

        LastMissionStats = stats;
        await _statsRepository.AddAsync(stats);
        return;
    }

    foreach (Vehicle enemy in Enemies)
    {
        GridPoint prevEnemyPos = enemy.Position;
        HashSet<GridPoint> occupiedByOtherEnemies = CollectOtherEnemyPositions(enemy);

        enemy.DecideNextStep(Grid, Devices, occupiedByOtherEnemies, Player.Position);

        bool isDirectCollision = enemy.Position == Player.Position;
        bool isSwapCollision = prevPlayerPos == enemy.Position && prevEnemyPos == Player.Position;

        if (isDirectCollision || isSwapCollision)
        {
            Status = GameStatus.Defeat;
            return;
        }
    }
}

public string CalculateRank()
{
    if (Level == null)
    {
        return "B";
    }

    if (CurrentTick <= Level.ParTicks && SwitchesUsed <= 5)
    {
        return "S";
    }

    if (CurrentTick <= (int)(Level.ParTicks * 1.5))
    {
        return "A";
    }

    return "B";
}
```

---

## 2.6. Реализация подсистемы хранения данных (CRUD) и инициализации уровней

Постоянное хранение игровых уровней и таблицы рекордов реализовано в обобщённом классе `JsonFileRepository<T>` (`Code/Storage/JsonFileRepository.cs`), реализующем интерфейс `IRepository<T> where T : IEntity`. Для работы с файловой системой и неблокирующего ввода-вывода применяются стандартные средства платформы .NET (`async`/`await`, `File.ReadAllTextAsync`, `File.WriteAllTextAsync`), а исключение конфликтов при одновременном обращении к файлу обеспечивается объектом `SemaphoreSlim(1, 1)` с гарантированным освобождением в блоке `finally` [1, 10].

Ключевым преимуществом реализации является использование `System.Text.Json` с опцией форматирования `WriteIndented = true` в сочетании с атрибутами `[JsonPolymorphic]` и `[JsonDerivedType]` на базовых классах `Vehicle` и `TrafficDevice` [10]. При записи объекта `GameLevel` в файл `Data/levels.json` сериализатор автоматически добавляет в JSON-объекты устройств и врагов служебное поле `"$type"` (например, `"light"`, `"bollard"`, `"patrol"`, `"interceptor"`), а при чтении — восстанавливает экземпляры точных производных классов. Исходный код обобщённого репозитория приведён в листинге 5.

Листинг 5 — Обобщённый файловый JSON-репозиторий `JsonFileRepository<T>`
```csharp
public class JsonFileRepository<T> : IRepository<T> where T : IEntity
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
    private readonly JsonSerializerOptions _jsonOptions;

    public JsonFileRepository(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Путь к файлу хранилища не может быть пустым.", nameof(filePath));
        }

        _filePath = filePath;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        EnsureDirectoryExists();
    }

    public async Task<List<T>> GetAllAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            return await ReadAllInternalAsync();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task AddAsync(T entity)
    {
        await _semaphore.WaitAsync();
        try
        {
            List<T> items = await ReadAllInternalAsync();
            items.Add(entity);
            await WriteAllInternalAsync(items);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task UpdateAsync(T entity, Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        await _semaphore.WaitAsync();
        try
        {
            List<T> items = await ReadAllInternalAsync();
            int index = items.FindIndex(item => predicate(item));
            if (index >= 0)
            {
                items[index] = entity;
                await WriteAllInternalAsync(items);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task DeleteAsync(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        await _semaphore.WaitAsync();
        try
        {
            List<T> items = await ReadAllInternalAsync();
            int removedCount = items.RemoveAll(item => predicate(item));
            if (removedCount > 0)
            {
                await WriteAllInternalAsync(items);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
```

При запуске веб-приложения в `Program.cs` вызывается статический метод `DefaultLevelsSeeder.SeedAsync(levelRepository)`. Если файл `Data/levels.json` ещё не существует или пуст, инициализатор программно формирует три сбалансированные миссии:
* **«Перекрёсток»** (сложность «Легко», эталон `ParTicks = 28`) — содержит 1 патруль (`PatrolEnemy`) и 2 светофора (`TrafficLight`);
* **«Кольцевая развязка»** (сложность «Средне», эталон `ParTicks = 34`) — содержит 1 перехватчик, 1 патруль, 2 светофора и 2 выдвижных барьера;
* **«Операция «Перехват»»** (сложность «Хардкор», эталон `ParTicks = 42`) — плотная сетка с 2 перехватчиками, 1 патрулём, 3 светофорами и 3 барьерами.

Каждый шаблон перед добавлением в репозиторий проходит обязательную проверку методом `level.Validate()`.

### Валидация уровней и обработка пользовательских исключений

Перед сохранением миссии в редакторе (или при начальной инициализации) вызывается метод `GameLevel.Validate()` (`Code/Domain/Levels/GameLevel.cs`). В случае обнаружения логических дефектов карты метод генерирует пользовательское исключение `LevelValidationException`. В компоненте редактора `LevelEditor.razor` вызов `level.Validate()` и запись в репозиторий обёрнуты в конструкцию `try-catch`, что позволяет перехватить нарушение правил без сбоя веб-сервера и отобразить предупреждение на экране (листинг 6).

Листинг 6 — Валидация карты уровня в `GameLevel.Validate()` и её перехват в `LevelEditor.SaveLevelAsync()`
```csharp
// Фрагмент GameLevel.Validate()
public void Validate()
{
    if (string.IsNullOrWhiteSpace(Title))
    {
        throw new LevelValidationException("Необходимо указать название миссии.");
    }

    if (Width <= 0 || Height <= 0 || FlatCells.Count != Width * Height)
    {
        throw new LevelValidationException("Размеры сетки уровня не соответствуют количеству клеток.");
    }

    // Подсчёт точек старта (А) и финиша (Б)...
    if (startCount != 1)
    {
        throw new LevelValidationException(startCount == 0
            ? "На карте отсутствует точка старта (А)."
            : "На карте должна быть ровно одна точка старта (А).");
    }

    if (finishCount != 1)
    {
        throw new LevelValidationException(finishCount == 0
            ? "На карте отсутствует точка финиша (Б)."
            : "На карте должна быть ровно одна точка финиша (Б).");
    }

    StartPoint = detectedStart;
    FinishPoint = detectedFinish;

    GameGrid grid = BuildGrid();
    List<GridPoint> path = grid.FindPathBfs(StartPoint, FinishPoint);
    if (path.Count == 0)
    {
        throw new LevelValidationException("Между точкой старта (А) и точкой финиша (Б) нет проходимого пути по дорогам.");
    }
}

// Фрагмент LevelEditor.SaveLevelAsync()
try
{
    // Формирование экземпляра GameLevel...
    level.Validate();

    if (_isEditMode)
    {
        await LevelRepository.UpdateAsync(level, existing => existing.Id == level.Id);
    }
    else
    {
        await LevelRepository.AddAsync(level);
    }

    Navigation.NavigateTo("/");
}
catch (LevelValidationException ex)
{
    _validationError = ex.Message;
}
```

---

## 2.7. Реализация пользовательского интерфейса на базе компонентов Blazor

Пользовательский интерфейс веб-приложения построен на базе Razor-компонентов ASP.NET Core Blazor в режиме `InteractiveServer` [6, 9] и оформлен в единой визуальной теме тактического GPS-радара (`wwwroot/css/app.css`). В соответствии с проектными ограничениями в слое представления полностью отсутствует пользовательский JavaScript-код: все взаимодействия обрабатываются на C#, а плавная анимация перемещения машин обеспечивается CSS-переходами (`transform: translate(...)`, `transition: transform 0.38s linear`).

### Главная страница приложения (`Home.razor`)

Компонент `Home.razor` доступен по корневому маршруту `/` (заголовок «Управление трафиком / Traffic Override») и реализует операции чтения (`Read`) и удаления (`Delete`) хранилища уровней, а также отображение таблицы результатов. При инициализации (`OnInitializedAsync`) компонент асинхронно запрашивает списки миссий и статистики из внедрённых сервисов `IRepository<GameLevel>` и `IRepository<MissionStats>`. Каждая карточка миссии выводит название, цветовой бейдж сложности, мини-превью сетки 12×12, телеметрические показатели (`ParTicks`, количество угроз и устройств) и кнопки действий: «Играть» (`/play/{level.Id}`), «Редактировать» (`/editor/{level.Id}`) и «Удалить». Правая боковая панель содержит таблицу последних 20 победных прохождений, отсортированных по убыванию даты `CompletedAt` (рисунок 4).

`[Место для вставки скриншота: главная страница «Управление трафиком / Traffic Override» со списком миссий, мини-картами 12×12 и таблицей результатов]`

Рисунок 4 — Главный экран приложения «Управление трафиком / Traffic Override»

### Экран прохождения уровня (`PlayLevel.razor`)

Компонент `PlayLevel.razor` (маршрут `/play/{LevelId:guid}`, заголовок «Прохождение уровня») загружает выбранный уровень в движок `SimulationEngine` и отображает многослойное поле тактического радара с координатными осями `A–L` (по горизонтали) и `1–12` (по вертикали):
* **нижний слой (`.grid-layer`)** отображает рельеф 12×12 (стены, проезжую часть, маркеры старта `A` и финиша `B`);
* **средний слой (`.devices-layer`)** выводит интерактивные кнопки устройств: круглые индикаторы светофоров (зелёный / красный) и выдвижные барьеры с числовым счётчиком оставшихся тиков активности или обратным отсчётом перезарядки `CD`;
* **верхний слой (`.vehicles-layer`)** визуализирует целевой автомобиль игрока, патрули со стрелкой направления (`↑`, `→`, `↓`, `←`) и перехватчики с ромбовидным маркером.

Автоматический ход времени организован стандартным таймером .NET `PeriodicTimer` с периодом `450 мс` (листинг 7). На панели диспетчера расположены элементы управления «Старт», «Пауза», «Шаг +1» (ручное выполнение одного тика на паузе) и «Рестарт», а также счётчики тиков, переключений и легенда радара (рисунок 5). При достижении статуса `Victory` или `Defeat` поверх поля выводится модальное окно с итоговым рангом или уведомлением о перехвате (рисунок 6).

Листинг 7 — Асинхронный цикл симуляции в компоненте `PlayLevel.razor`
```csharp
private async Task RunTimerLoopAsync(CancellationToken token)
{
    using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMilliseconds(450));
    try
    {
        while (await timer.WaitForNextTickAsync(token))
        {
            bool shouldStop = false;

            await InvokeAsync(async () =>
            {
                if (token.IsCancellationRequested || Engine.Status != GameStatus.Running)
                {
                    shouldStop = true;
                    return;
                }

                await Engine.StepTickAsync();
                if (Engine.Status != GameStatus.Running)
                {
                    shouldStop = true;
                }

                StateHasChanged();
            });

            if (shouldStop)
            {
                break;
            }
        }
    }
    catch (OperationCanceledException)
    {
        // Ожидаемое завершение цикла при паузе, рестарте или закрытии страницы.
    }
}
```

`[Место для вставки скриншота: экран активной симуляции уровня «Кольцевая развязка» с отображением светофоров, барьеров, машин и панели диспетчера]`

Рисунок 5 — Игровой экран симуляции и панель управления диспетчера

`[Место для вставки скриншота: модальное окно успешного завершения миссии с отображением итогового ранга S/A/B, тиков и переключений]`

Рисунок 6 — Модальное окно завершения миссии при достижении финиша

### Визуальный редактор уровней (`LevelEditor.razor`)

Компонент `LevelEditor.razor` обслуживает два маршрута — `/editor` (режим создания `Create`, заголовок «Редактор уровней / Новая миссия») и `/editor/{LevelId:guid}` (режим редактирования `Update`, заголовок «Редактор уровней / Редактирование миссии»). Пользователь задаёт название миссии, сложность и эталонное время `ParTicks`, после чего проектирует карту на интерактивной сетке 12×12 при помощи палитры из девяти инструментов: «Дорога», «Здание/Блок», «Старт (А)», «Финиш (Б)», «Светофор», «Барьер», «Патруль», «Перехватчик» и «Ластик».

Для однозначной и предсказуемой разметки карты реализована единая логика замены содержимого клетки через вспомогательный метод `ReplaceCell` (вызывающий `RemoveEntitiesAt`): применение любой кисти (включая «Дорога») полностью замещает прежнее содержимое клетки (удаляет ранее установленные устройства, врагов, маркеры `Start` и `Finish`) и задаёт новый тип поверхности. Исключение составляет повторный клик кистью «Патруль» по уже размещённой патрульной машине, который поворачивает её начальное направление на 90° по часовой стрелке (`RotateClockwise`), а кисть «Ластик» за один клик очищает клетку, переводя её в `CellType.Empty`. При нажатии «Сохранить уровень» выполняется валидация `level.Validate()`, и при нарушении ограничений под палитрой выводится информативный блок с текстом перехваченного `LevelValidationException` (рисунок 7).

`[Место для вставки скриншота: экран «Редактор уровней» с сеткой 12×12, палитрой инструментов и сообщением об ошибке валидации LevelValidationException]`

Рисунок 7 — Редактор уровней (CRUD) в режиме редактирования с демонстрацией сообщения валидации

---

## 2.8. Тестирование и отладка программного продукта

На этапе отладки и проверки качества выполнена компиляция проекта на целевом фреймворке `net9.0` (сборка `TrafficSimulator` завершилась успешно: 0 ошибок и 0 предупреждений) и проведено функциональное сценарное тестирование всех ключевых подсистем: CRUD-операций редактора и главной страницы, механизма валидации карт, игровой симуляции (алгоритмов BFS, работы светофоров и барьеров, прямой и встречной коллизий), а также сохранения данных в JSON-файлах `Data/levels.json` и `Data/records.json` между перезапусками приложения.

В процессе тестирования штатных игровых сценариев в хранилище `Data/records.json` были зафиксированы реальные записи прохождения встроенных миссий: уровень «Перекрёсток» пройден за 22 тика при 1–3 переключениях устройств (итоговый ранг `S`), уровень «Кольцевая развязка» — за 28 тиков при 2 переключениях (ранг `S`), уровень «Операция «Перехват»» — за 41 тик при 7 переключениях (ранг `A`, так как число переключений превысило порог `5` для ранга `S` при `ParTicks = 42`).

Сводный перечень проведённых функциональных тест-кейсов и их результаты приведены в таблице 2.2.

Таблица 2.2 — Результаты функционального тестирования веб-приложения

| № | Проверяемый сценарий / модуль | Входные данные и действия | Ожидаемый результат | Фактический результат |
| :---: | :--- | :--- | :--- | :--- |
| ТК-01 | Автоматическая инициализация хранилища (`DefaultLevelsSeeder`) | Первый запуск при пустом или отсутствующем `Data/levels.json` | Создание и валидация 3 миссий («Перекрёсток», «Кольцевая развязка», «Операция «Перехват»») | Выполнено успешно; 3 уровня записаны в `levels.json` |
| ТК-02 | Создание нового уровня (CRUD: Create) | Открытие `/editor`, ввод названия, расстановка `A`, `B`, дорог и 1 патруля, сохранение | Валидация проходит, уровень добавляется в `levels.json` и отображается на главной странице | Выполнено успешно |
| ТК-03 | Валидация: отсутствие точки старта или финиша | Попытка сохранить карту в `/editor` без клетки `Start` (или `Finish`) | Выбрасывается `LevelValidationException`; приложение не падает, выводится текст ошибки | Выполнено успешно |
| ТК-04 | Валидация: отсутствие проходимого пути | Попытка сохранить карту, где `A` и `B` разделены стенами `CellType.Empty` | `FindPathBfs` возвращает пустой список, выбрасывается `LevelValidationException` | Выполнено успешно |
| ТК-05 | Обновление и удаление уровня (CRUD: Update, Delete) | Редактирование уровня по `/editor/{id}`, сохранение; затем удаление кнопкой «Удалить» | Изменения сохраняются в `levels.json`; после удаления карточка исчезает из списка | Выполнено успешно |
| ТК-06 | Остановка транспорта на красный светофор (`TrafficLight`) | Переключение светофора перед `TargetVehicle` и `PatrolEnemy` в состояние `IsBlocking = true` | Обе машины останавливаются перед клеткой светофора и ждут переключения на зелёный | Выполнено успешно |
| ТК-07 | Автоматический цикл выдвижного барьера (`RetractableBollard`) | Подъём барьера на карте и выполнение 10 тиков через «Шаг +1» | Барьер блокирует проезд 6 тиков, на 6-м тике опускается и уходит в перезарядку на 4 тика | Выполнено успешно |
| ТК-08 | Объезд и ускорение перехватчика (`InterceptorEnemy`) | Перекрытие кратчайшего пути перехватчику при наличии объездной дороги и проверка прямой видимости | Перехватчик перестраивает маршрут BFS в обход барьера; на прямой видимости ходит каждые 1 тик | Выполнено успешно |
| ТК-09 | Победа и сохранение рекорда (`SimulationEngine`) | Прохождение уровня «Перекрёсток» до клетки `Finish` за 22 тика при 2 переключениях | Статус `Victory`, присвоен ранг `S`, запись добавлена в `Data/records.json` | Выполнено успешно (зафиксировано в `records.json`) |
| ТК-10 | Перехват при встречной swap-коллизии | Вывод целевого автомобиля и патруля навстречу друг другу на соседних клетках в один тик | Фиксация `isSwapCollision`, переход в статус `Defeat` и остановка таймера | Выполнено успешно |
| ТК-11 | Сохранение состояния между перезапусками | Перезапуск веб-сервера после создания уровня и завершения миссии | Пользовательские уровни и таблица рекордов считываются из `Data/` без потерь | Выполнено успешно |

Все 11 функциональных тест-кейсов завершились с ожидаемым результатом. Критических дефектов, нарушений инкапсуляции, необработанных исключений или рассинхронизации файлового хранилища в ходе тестирования не выявлено.

---

# ЗАКЛЮЧЕНИЕ

В ходе выполнения курсового проекта по дисциплине «Объектно-ориентированное программирование» разработано и отлажено веб-приложение «Traffic Override» для тактического моделирования и управления дорожным трафиком на платформе .NET 9 и языке C# с использованием технологии ASP.NET Core Blazor.

По результатам проделанной работы сформулированы выводы по каждой из задач, поставленных во введении:

1. **Проведён анализ предметной области и программных аналогов.** Изучены особенности дискретных пошаговых симуляторов транспортных потоков на ортогональной сетке, выполнен сравнительный анализ существующих игровых систем (Mini Motorways, Rail Route, Freeways, клеточных моделей трафика), выявлены их ограничения и сформулированы детальные функциональные требования к разрабатываемому приложению.
2. **Обоснован выбор стека технологий и определено применение принципов ООП.** Использование языка C# и платформы .NET 9 в сочетании с ASP.NET Core Blazor (режим Interactive Server) и `System.Text.Json` обеспечило моноязычную разработку серверной логики и пользовательского интерфейса без привлечения JavaScript и сторонних библиотек, сосредоточив архитектуру на инкапсуляции, наследовании, абстракциях, полиморфизме, обобщениях и обработке исключений.
3. **Спроектирована четырёхслойная объектно-ориентированная архитектура.** Кодовая база разделена на независимые слои `Domain`, `Storage`, `Services` и `Visual`, что изолировало бизнес-правила предметной области от веб-оболочки и формата хранения данных. Спроектированы перечисления (`CellType`, `Direction`, `GameStatus`), структуры (`GridPoint`, `MissionStats`), абстрактные классы (`Vehicle`, `TrafficDevice`), интерфейсы (`IEntity`, `IRepository<T>`) и пользовательское исключение `LevelValidationException`.
4. **Реализованы доменная модель, движок симуляции и JSON-хранилище.** Разработаны полиморфные классы транспортных средств (`TargetVehicle`, `PatrolEnemy`, `InterceptorEnemy`) и устройств (`TrafficLight`, `RetractableBollard`), алгоритм поиска кратчайшего пути в ширину (`FindPathBfs`) с поддержкой обхода заблокированных узлов и проверки прямой видимости (`HasLineOfSight`), игровой движок `SimulationEngine` с обработкой прямой и встречной (`swap`) коллизий, а также потокобезопасный обобщённый репозиторий `JsonFileRepository<T>` и инициализатор стартовых миссий `DefaultLevelsSeeder`.
5. **Разработан интерактивный веб-интерфейс и полный набор CRUD-операций.** Созданы компоненты главной страницы диспетчерского пульта (`Home.razor`), экрана тактической симуляции с пошаговым и автоматическим режимами (`PlayLevel.razor`) и визуального конструктора карт (`LevelEditor.razor`), поддерживающего создание, редактирование, валидацию и удаление миссий.
6. **Проведено тестирование программного продукта.** Сборка проекта на .NET 9 выполнена без ошибок и предупреждений, а прогон 11 функциональных тест-кейсов подтвердил корректность пошаговой симуляции, алгоритмов маршрутизации и перехвата, обработки исключений валидации и сохранности уровней и рекордов в JSON-файлах при перезапуске приложения.

Таким образом, цель курсового проекта — разработка веб-приложения для тактического моделирования и управления дорожным трафиком — достигнута в полном объёме. Приложение может быть в дальнейшем расширено за счёт добавления новых типов транспортных средств и устройств регулирования путём наследования от существующих абстрактных классов без изменения ядра движка симуляции.

---

# СПИСОК ИСПОЛЬЗОВАННОЙ ЛИТЕРАТУРЫ

1. Прайс М. C# 10 и .NET 6. Современная кросс-платформенная разработка / М. Прайс ; пер. с англ. С. Черникова. — 6-е изд. — СПб. : Питер, 2023. — 844 с. — (Серия «Для профессионалов»). — ISBN 978-5-4461-2249-3.
2. Троелсен Э. Язык программирования C# 9 и платформа .NET 5: основные принципы и практики программирования / Э. Троелсен, Ф. Джепикс ; пер. с англ. и ред. Ю. Н. Артеменко. — 10-е изд. — М. : Диалектика ; СПб. : Диалектика, 2022. — 1391 с. — (Профессионалам от профессионалов). — ISBN 978-5-907458-67-3.
3. Албахари Дж. C# 9.0. Справочник. Полное описание языка / Дж. Албахари ; пер. с англ. и ред. Ю. Н. Артеменко. — М. : Диалектика ; СПб. : Диалектика, 2021. — 1056 с. — ISBN 978-5-907365-81-0.
4. Васильев А. Н. Программирование на C#. Основные сведения / А. Н. Васильев. — М. : Эксмо, 2018. — 582 с. — (Российский компьютерный бестселлер). — ISBN 978-5-04-092519-3.
5. Тюкачев Н. А. C#. Программирование : учебное пособие : в 3 ч. / Н. А. Тюкачев, В. Г. Хлебостроев ; Воронежский гос. ун-т. — Воронеж : Изд.-полиграфический центр Воронежского гос. ун-та, 2013. — (Учебник Воронежского государственного университета).
6. Фримен А. ASP.NET Core MVC с примерами на C# для профессионалов / А. Фримен ; пер. с англ. — 9-е изд. — СПб. : Диалектика, 2023. — 1152 с. — ISBN 978-5-907458-87-1.
7. Гамма Э. Приёмы объектно-ориентированного проектирования. Паттерны проектирования / Э. Гамма, Р. Хелм, Р. Джонсон, Дж. Влиссидес. — СПб. : Питер, 2022. — 366 с. — (Серия «Классика computer science»). — ISBN 978-5-4461-1595-2.
8. Документация по C# / Официальная документация Microsoft Learn // URL: https://learn.microsoft.com/ru-ru/dotnet/csharp/ (дата обращения: 10.12.2026).
9. Обзор ASP.NET Core Blazor / Официальная документация Microsoft Learn // URL: https://learn.microsoft.com/ru-ru/aspnet/core/blazor/ (дата обращения: 10.12.2026).
10. Сериализация и десериализация JSON в .NET (System.Text.Json) / Официальная документация Microsoft Learn // URL: https://learn.microsoft.com/ru-ru/dotnet/standard/serialization/system-text-json/overview (дата обращения: 10.12.2026).
11. METANIT.COM — Руководство по языку программирования C# и платформе .NET // URL: https://metanit.com/sharp/tutorial/ (дата обращения: 10.12.2026).
