using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;

namespace TrafficSimulator.Code.Domain.Vehicles
{
    /// <summary>
    /// Патрульный автомобиль противника, движущийся по прямой линии в направлении <see cref="Vehicle.CurrentDirection"/>
    /// с разворотом в тупиках и ожиданием перед закрытыми устройствами управления трафиком.
    /// </summary>
    public class PatrolEnemy : Vehicle
    {
        /// <summary>
        /// Инициализирует патрульную машину со значениями по умолчанию.
        /// </summary>
        public PatrolEnemy()
            : base("Патруль", default, Direction.Right, 2)
        {
        }

        /// <summary>
        /// Инициализирует патрульную машину в заданной точке спавна с начальным направлением.
        /// </summary>
        /// <param name="position">Координата спавна патрульной машины.</param>
        /// <param name="currentDirection">Начальное направление патрулирования.</param>
        public PatrolEnemy(GridPoint position, Direction currentDirection = Direction.Right)
            : base("Патруль", position, currentDirection, 2)
        {
        }

        /// <summary>
        /// Определяет следующую клетку патруля: продолжает движение прямо по дороге,
        /// а при встрече стены или тупика разворачивается на 180° (либо выбирает доступный поворот).
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств трафика (проверяется в <see cref="Vehicle.DecideNextStep"/>).</param>
        /// <param name="targetPos">Позиция игрока (патрулем при выборе траектории не используется).</param>
        /// <returns>Координата следующей дорожной клетки или <c>null</c>, если машина окружена стенами.</returns>
        protected override GridPoint? CalculateNextStep(
            GameGrid grid,
            IReadOnlyList<TrafficDevice> devices,
            GridPoint targetPos)
        {
            GridPoint ahead = Position.GetAdjacent(CurrentDirection);
            if (grid.IsRoad(ahead))
            {
                return ahead;
            }

            Direction opposite = GetOppositeDirection(CurrentDirection);
            GridPoint back = Position.GetAdjacent(opposite);
            if (grid.IsRoad(back))
            {
                CurrentDirection = opposite;
                return back;
            }

            foreach (Direction sideDirection in GetPerpendicularDirections(CurrentDirection))
            {
                GridPoint side = Position.GetAdjacent(sideDirection);
                if (grid.IsRoad(side))
                {
                    CurrentDirection = sideDirection;
                    return side;
                }
            }

            return null;
        }

        /// <summary>
        /// Создаёт глубокую копию патрульной машины для изолированной игровой сессии.
        /// </summary>
        /// <returns>Новый экземпляр <see cref="PatrolEnemy"/>.</returns>
        public override Vehicle Clone()
        {
            return CopyBaseStateTo(new PatrolEnemy());
        }

        /// <summary>
        /// Возвращает направление, противоположное заданному (разворот на 180°).
        /// </summary>
        /// <param name="direction">Текущее направление движения.</param>
        /// <returns>Противоположное значение <see cref="Direction"/>.</returns>
        private static Direction GetOppositeDirection(Direction direction)
        {
            return direction switch
            {
                Direction.Up => Direction.Down,
                Direction.Down => Direction.Up,
                Direction.Left => Direction.Right,
                Direction.Right => Direction.Left,
                _ => Direction.Right
            };
        }

        /// <summary>
        /// Возвращает пару перпендикулярных направлений для поиска поворота в тупике на изгибе дороги.
        /// </summary>
        /// <param name="direction">Текущее направление движения.</param>
        /// <returns>Массив из двух перпендикулярных направлений.</returns>
        private static Direction[] GetPerpendicularDirections(Direction direction)
        {
            return direction is Direction.Up or Direction.Down
                ? new[] { Direction.Right, Direction.Left }
                : new[] { Direction.Down, Direction.Up };
        }
    }
}
