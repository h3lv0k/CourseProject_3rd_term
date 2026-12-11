using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;
using TrafficSimulator.Code.Storage;

namespace TrafficSimulator.Code.Services
{
    /// <summary>
    /// Игровой движок пошаговой симуляции тактического трафика.
    /// Управляет жизненным циклом игровой сессии, обновлением устройств, перемещением транспорта,
    /// обнаружением коллизий и сохранением результатов миссии.
    /// </summary>
    public class SimulationEngine
    {
        private static readonly IReadOnlySet<GridPoint> EmptyOccupiedSet = new HashSet<GridPoint>();

        private readonly IRepository<MissionStats> _statsRepository;

        /// <summary>
        /// Исходный загруженный уровень текущей сессии.
        /// </summary>
        public GameLevel? Level { get; private set; }

        /// <summary>
        /// Активная игровая сетка текущей сессии.
        /// </summary>
        public GameGrid? Grid { get; private set; }

        /// <summary>
        /// Целевой автомобиль игрока.
        /// </summary>
        public TargetVehicle? Player { get; private set; }

        /// <summary>
        /// Список клонированных устройств управления трафиком на текущей карте.
        /// </summary>
        public List<TrafficDevice> Devices { get; private set; } = new List<TrafficDevice>();

        /// <summary>
        /// Список клонированных машин-противников на текущей карте.
        /// </summary>
        public List<Vehicle> Enemies { get; private set; } = new List<Vehicle>();

        /// <summary>
        /// Текущий статус игровой сессии.
        /// </summary>
        public GameStatus Status { get; private set; } = GameStatus.Ready;

        /// <summary>
        /// Количество игровых тиков, прошедших с начала заезда.
        /// </summary>
        public int CurrentTick { get; private set; }

        /// <summary>
        /// Количество переключений устройств трафика, выполненных игроком за текущий заезд.
        /// </summary>
        public int SwitchesUsed { get; private set; }

        /// <summary>
        /// Итоговый ранг за последнее успешное прохождение миссии (<c>S</c>, <c>A</c> или <c>B</c>).
        /// </summary>
        public string LastRank { get; private set; } = string.Empty;

        /// <summary>
        /// Запись статистики последнего завершённого заезда (при победе).
        /// </summary>
        public MissionStats? LastMissionStats { get; private set; }

        /// <summary>
        /// Инициализирует игровой движок с репозиторием для сохранения рекордов прохождения.
        /// </summary>
        /// <param name="statsRepository">Репозиторий статистики прохождения миссий.</param>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="statsRepository"/> равен <c>null</c>.</exception>
        public SimulationEngine(IRepository<MissionStats> statsRepository)
        {
            _statsRepository = statsRepository ?? throw new ArgumentNullException(nameof(statsRepository));
        }

        /// <summary>
        /// Загружает уровень и инициализирует новую изолированную игровую сессию.
        /// </summary>
        /// <param name="level">Шаблон игрового уровня.</param>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="level"/> равен <c>null</c>.</exception>
        public void LoadLevel(GameLevel level)
        {
            ArgumentNullException.ThrowIfNull(level);

            Level = level;
            (GameGrid grid, TargetVehicle player, List<TrafficDevice> devices, List<Vehicle> enemies) =
                level.CreateRuntimeSession();

            Grid = grid;
            Player = player;
            Devices = devices;
            Enemies = enemies;

            CurrentTick = 0;
            SwitchesUsed = 0;
            LastRank = string.Empty;
            LastMissionStats = null;
            Status = GameStatus.Ready;
        }

        /// <summary>
        /// Запускает или возобновляет автоматическую симуляцию, если уровень загружен и заезд не завершён.
        /// </summary>
        public void Start()
        {
            if (Level != null && (Status == GameStatus.Ready || Status == GameStatus.Paused))
            {
                Status = GameStatus.Running;
            }
        }

        /// <summary>
        /// Приостанавливает активную симуляцию для оценки обстановки или пошагового режима.
        /// </summary>
        public void Pause()
        {
            if (Status == GameStatus.Running)
            {
                Status = GameStatus.Paused;
            }
        }

        /// <summary>
        /// Мгновенно перезапускает текущий уровень, пересоздавая сессию из исходного шаблона.
        /// </summary>
        public void Restart()
        {
            if (Level != null)
            {
                LoadLevel(Level);
            }
        }

        /// <summary>
        /// Переключает состояние указанного устройства управления трафиком и увеличивает счётчик переключений,
        /// если состояние устройства фактически изменилось.
        /// </summary>
        /// <param name="device">Устройство трафика на активной карте.</param>
        /// <returns><c>true</c>, если переключение выполнено; иначе <c>false</c>.</returns>
        public bool ToggleDevice(TrafficDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);

            if (Status is not (GameStatus.Ready or GameStatus.Running or GameStatus.Paused))
            {
                return false;
            }

            bool wasBlocking = device.IsBlocking;
            device.Toggle();

            if (device.IsBlocking != wasBlocking)
            {
                SwitchesUsed++;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Переключает устройство управления трафиком, расположенное в указанной клетке сетки.
        /// </summary>
        /// <param name="position">Координата клетки с устройством.</param>
        /// <returns><c>true</c>, если устройство найдено и переключено; иначе <c>false</c>.</returns>
        public bool ToggleDeviceAt(GridPoint position)
        {
            TrafficDevice? device = Devices.FirstOrDefault(d => d.Position == position);
            return device != null && ToggleDevice(device);
        }

        /// <summary>
        /// Выполняет один игровой тик: обновляет таймеры устройств, перемещает машину игрока,
        /// проверяет достижение финиша и обрабатывает движение врагов с проверкой прямой и встречной (swap) коллизий.
        /// </summary>
        /// <returns>Задача, представляющая асинхронное выполнение одного тика симуляции.</returns>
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

            // 1. Увеличить счётчик тиков.
            CurrentTick++;

            // 2. Обновить таймеры всех устройств трафика.
            foreach (TrafficDevice device in Devices)
            {
                device.OnTick();
            }

            // 3. Запомнить предыдущую позицию игрока для обнаружения swap-коллизии.
            GridPoint prevPlayerPos = Player.Position;

            // 4. Выполнить ход целевого автомобиля игрока к точке финиша.
            Player.DecideNextStep(Grid, Devices, EmptyOccupiedSet, Level.FinishPoint);

            // 5. Проверить условие победы.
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

            // 6. Последовательно обработать ход каждого врага и проверить два условия перехвата.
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

        /// <summary>
        /// Вычисляет итоговый ранг успешного прохождения миссии (<c>S</c>, <c>A</c> или <c>B</c>)
        /// на основе затраченных тиков, эталонного времени уровня и числа переключений устройств.
        /// </summary>
        /// <returns>Строка с рангом: <c>"S"</c>, <c>"A"</c> или <c>"B"</c>.</returns>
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

        /// <summary>
        /// Собирает множество координат, занятых всеми врагами, кроме указанного,
        /// чтобы предотвратить наложение вражеских машин на одну клетку.
        /// </summary>
        /// <param name="currentEnemy">Текущий враг, для которого строится набор занятых клеток.</param>
        /// <returns>Множество координат остальных врагов.</returns>
        private HashSet<GridPoint> CollectOtherEnemyPositions(Vehicle currentEnemy)
        {
            HashSet<GridPoint> occupied = new HashSet<GridPoint>();

            foreach (Vehicle other in Enemies)
            {
                if (!ReferenceEquals(other, currentEnemy))
                {
                    occupied.Add(other.Position);
                }
            }

            return occupied;
        }
    }
}
