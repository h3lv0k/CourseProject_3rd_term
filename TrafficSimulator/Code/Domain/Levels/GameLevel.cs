using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Exceptions;
using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;
using TrafficSimulator.Code.Storage;

namespace TrafficSimulator.Code.Domain.Levels
{
    /// <summary>
    /// Представляет сохранённый шаблон игрового уровня (карту, устройства трафика и начальных врагов),
    /// поддерживающий валидацию маршрута и создание изолированной игровой сессии.
    /// </summary>
    public class GameLevel : IEntity
    {
        /// <summary>
        /// Уникальный идентификатор уровня.
        /// </summary>
        public Guid Id { get; set; } = Guid.NewGuid();

        /// <summary>
        /// Название миссии, отображаемое в меню и таблице рекордов.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Уровень сложности миссии (<c>Легко</c>, <c>Средне</c>, <c>Хардкор</c>).
        /// </summary>
        public string Difficulty { get; set; } = "Легко";

        /// <summary>
        /// Ширина карты в клетках (по умолчанию 12).
        /// </summary>
        public int Width { get; set; } = GameGrid.DefaultSize;

        /// <summary>
        /// Высота карты в клетках (по умолчанию 12).
        /// </summary>
        public int Height { get; set; } = GameGrid.DefaultSize;

        /// <summary>
        /// Эталонное время прохождения в тиках, используемое для расчёта итогового ранга.
        /// </summary>
        public int ParTicks { get; set; } = 30;

        /// <summary>
        /// Одномерное представление сетки (<see cref="CellType"/> в виде целых чисел, построчно: <c>y * Width + x</c>)
        /// для удобной сериализации в JSON.
        /// </summary>
        public List<int> FlatCells { get; set; } = new List<int>();

        /// <summary>
        /// Координата стартовой клетки уровня (точка А).
        /// </summary>
        public GridPoint StartPoint { get; set; }

        /// <summary>
        /// Координата финишной клетки уровня (точка Б).
        /// </summary>
        public GridPoint FinishPoint { get; set; }

        /// <summary>
        /// Исходный набор устройств управления трафиком, расставленных на уровне.
        /// </summary>
        public List<TrafficDevice> InitialDevices { get; set; } = new List<TrafficDevice>();

        /// <summary>
        /// Исходный набор машин-противников, расставленных на уровне.
        /// </summary>
        public List<Vehicle> InitialEnemies { get; set; } = new List<Vehicle>();

        /// <summary>
        /// Преобразует плоский список <see cref="FlatCells"/> в двумерную игровую сетку <see cref="GameGrid"/>.
        /// </summary>
        /// <returns>Заполненный экземпляр <see cref="GameGrid"/> размером <see cref="Width"/> × <see cref="Height"/>.</returns>
        public GameGrid BuildGrid()
        {
            GameGrid grid = new GameGrid(Width, Height);

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int index = y * Width + x;
                    if (index < FlatCells.Count && Enum.IsDefined(typeof(CellType), FlatCells[index]))
                    {
                        grid.Cells[x, y] = (CellType)FlatCells[index];
                    }
                    else
                    {
                        grid.Cells[x, y] = CellType.Empty;
                    }
                }
            }

            return grid;
        }

        /// <summary>
        /// Проверяет корректность карты уровня: наличие названия, ровно одной точки старта и одной точки финиша,
        /// а также существование проходимого дорожного маршрута между ними (через BFS).
        /// </summary>
        /// <exception cref="LevelValidationException">
        /// Выбрасывается при отсутствии названия, нарушении размеров карты, отсутствии или дублировании старта/финиша
        /// либо при отсутствии проходимого маршрута между точками старта и финиша.
        /// </exception>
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

            int startCount = 0;
            int finishCount = 0;
            GridPoint detectedStart = default;
            GridPoint detectedFinish = default;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    CellType cell = (CellType)FlatCells[y * Width + x];
                    if (cell == CellType.Start)
                    {
                        startCount++;
                        detectedStart = new GridPoint(x, y);
                    }
                    else if (cell == CellType.Finish)
                    {
                        finishCount++;
                        detectedFinish = new GridPoint(x, y);
                    }
                }
            }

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

        /// <summary>
        /// Создаёт изолированный набор объектов для запуска игровой сессии:
        /// новую сетку, целевую машину игрока на старте и глубокие копии (<see cref="TrafficDevice.Clone"/>,
        /// <see cref="Vehicle.Clone"/>) всех устройств и врагов.
        /// </summary>
        /// <returns>
        /// Кортеж с сеткой <c>Grid</c>, машиной игрока <c>Player</c>, списком устройств <c>Devices</c>
        /// и списком врагов <c>Enemies</c>.
        /// </returns>
        public (GameGrid Grid, TargetVehicle Player, List<TrafficDevice> Devices, List<Vehicle> Enemies) CreateRuntimeSession()
        {
            GameGrid grid = BuildGrid();
            TargetVehicle player = new TargetVehicle(StartPoint);
            List<TrafficDevice> devices = InitialDevices.Select(device => device.Clone()).ToList();
            List<Vehicle> enemies = InitialEnemies.Select(enemy => enemy.Clone()).ToList();

            return (grid, player, devices, enemies);
        }
    }
}
