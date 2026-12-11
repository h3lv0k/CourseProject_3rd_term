using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;

namespace TrafficSimulator.Code.Domain.Vehicles
{
    /// <summary>
    /// Автомобиль-перехватчик противника. Преследует цель по кратчайшему маршруту (BFS)
    /// в обход закрытых устройств трафика и ускоряется вдвое при прямой видимости цели.
    /// </summary>
    public class InterceptorEnemy : Vehicle
    {
        private HashSet<GridPoint> _currentBlockedCells = new HashSet<GridPoint>();

        /// <summary>
        /// Инициализирует перехватчик со значениями по умолчанию.
        /// </summary>
        public InterceptorEnemy()
            : base("Перехватчик", default, Direction.Right, 2)
        {
        }

        /// <summary>
        /// Инициализирует перехватчик в заданной стартовой позиции.
        /// </summary>
        /// <param name="position">Координата спавна перехватчика на сетке.</param>
        /// <param name="currentDirection">Начальное направление ориентации.</param>
        public InterceptorEnemy(GridPoint position, Direction currentDirection = Direction.Right)
            : base("Перехватчик", position, currentDirection, 2)
        {
        }

        /// <summary>
        /// Обновляет актуальный список заблокированных устройствами клеток и делегирует выполнение хода базовому классу.
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств управления трафиком.</param>
        /// <param name="occupiedByOtherEnemies">Клетки, занятые другими врагами.</param>
        /// <param name="targetPos">Текущая координата цели игрока.</param>
        /// <returns>Новая позиция перехватчика или <c>null</c>, если ход не выполнен.</returns>
        public override GridPoint? DecideNextStep(
            GameGrid grid,
            IReadOnlyList<TrafficDevice> devices,
            IReadOnlySet<GridPoint> occupiedByOtherEnemies,
            GridPoint targetPos)
        {
            ArgumentNullException.ThrowIfNull(devices);
            _currentBlockedCells = CollectBlockedCells(devices);
            return base.DecideNextStep(grid, devices, occupiedByOtherEnemies, targetPos);
        }

        /// <summary>
        /// Возвращает эффективный интервал перемещения: 1 тик при наличии прямой видимости до цели
        /// без стен и закрытых барьеров, иначе <see cref="Vehicle.BaseMoveIntervalTicks"/> (2 тика).
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="targetPos">Текущая позиция целевого автомобиля игрока.</param>
        /// <returns><c>1</c>, если цель находится на линии прямой видимости; иначе <see cref="Vehicle.BaseMoveIntervalTicks"/>.</returns>
        public override int GetEffectiveMoveInterval(GameGrid grid, GridPoint targetPos)
        {
            ArgumentNullException.ThrowIfNull(grid);

            if (grid.HasLineOfSight(Position, targetPos, _currentBlockedCells))
            {
                return 1;
            }

            return BaseMoveIntervalTicks;
        }

        /// <summary>
        /// Строит кратчайший маршрут преследования (BFS) до текущей позиции цели,
        /// рассматривая клетки с закрытыми светофорами и барьерами как непроходимые препятствия.
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств управления трафиком.</param>
        /// <param name="targetPos">Текущая позиция целевого автомобиля игрока.</param>
        /// <returns>Следующая клетка маршрута преследования или <c>null</c>, если все пути перекрыты.</returns>
        protected override GridPoint? CalculateNextStep(
            GameGrid grid,
            IReadOnlyList<TrafficDevice> devices,
            GridPoint targetPos)
        {
            HashSet<GridPoint> blockedCells = CollectBlockedCells(devices);
            List<GridPoint> path = grid.FindPathBfs(Position, targetPos, blockedCells);
            return path.Count > 1 ? path[1] : null;
        }

        /// <summary>
        /// Создаёт глубокую копию перехватчика для изолированной игровой сессии.
        /// </summary>
        /// <returns>Новый экземпляр <see cref="InterceptorEnemy"/>.</returns>
        public override Vehicle Clone()
        {
            return CopyBaseStateTo(new InterceptorEnemy());
        }
    }
}
