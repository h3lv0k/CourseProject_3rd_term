using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;

namespace TrafficSimulator.Code.Domain.Vehicles
{
    /// <summary>
    /// Целевой автомобиль игрока, следующий по кратчайшему дорожному маршруту от старта к финишу.
    /// При планировании маршрута игнорирует устройства трафика, но останавливается перед закрытым проездом.
    /// </summary>
    public class TargetVehicle : Vehicle
    {
        /// <summary>
        /// Инициализирует целевой автомобиль игрока со значениями по умолчанию.
        /// </summary>
        public TargetVehicle()
            : base("Цель", default, Direction.Right, 2)
        {
        }

        /// <summary>
        /// Инициализирует целевой автомобиль игрока в заданной стартовой позиции.
        /// </summary>
        /// <param name="position">Стартовая координата автомобиля на сетке.</param>
        /// <param name="currentDirection">Начальное направление ориентации автомобиля.</param>
        public TargetVehicle(GridPoint position, Direction currentDirection = Direction.Right)
            : base("Цель", position, currentDirection, 2)
        {
        }

        /// <summary>
        /// Вычисляет следующий шаг к точке финиша с помощью BFS исключительно по топологии дорог,
        /// не объезжая закрытые светофоры и барьеры.
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств трафика (учитывается позже на этапе проверки проезда).</param>
        /// <param name="targetPos">Координата точки финиша (<see cref="CellType.Finish"/>).</param>
        /// <returns>Следующая клетка маршрута либо <c>null</c>, если цель достигнута или путь не существует.</returns>
        protected override GridPoint? CalculateNextStep(
            GameGrid grid,
            IReadOnlyList<TrafficDevice> devices,
            GridPoint targetPos)
        {
            List<GridPoint> path = grid.FindPathBfs(Position, targetPos);
            return path.Count > 1 ? path[1] : null;
        }

        /// <summary>
        /// Создаёт глубокую копию целевого автомобиля с текущим состоянием.
        /// </summary>
        /// <returns>Новый экземпляр <see cref="TargetVehicle"/>.</returns>
        public override Vehicle Clone()
        {
            return CopyBaseStateTo(new TargetVehicle());
        }
    }
}
