using System.Text.Json.Serialization;
using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;

namespace TrafficSimulator.Code.Domain.Vehicles
{
    /// <summary>
    /// Абстрактный базовый класс транспортного средства в тактическом симуляторе трафика.
    /// Инкапсулирует состояние, скорость перемещения и общий алгоритм принятия решения о шаге.
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
    [JsonDerivedType(typeof(TargetVehicle), "target")]
    [JsonDerivedType(typeof(PatrolEnemy), "patrol")]
    [JsonDerivedType(typeof(InterceptorEnemy), "interceptor")]
    public abstract class Vehicle
    {
        private Guid _id;
        private string _name = string.Empty;
        private GridPoint _position;
        private Direction _currentDirection;
        private int _baseMoveIntervalTicks = 2;
        private int _ticksSinceLastMove;

        /// <summary>
        /// Уникальный идентификатор транспортного средства.
        /// </summary>
        public Guid Id
        {
            get => _id;
            set => _id = value;
        }

        /// <summary>
        /// Отображаемое название транспортного средства.
        /// </summary>
        public string Name
        {
            get => _name;
            set => _name = value ?? string.Empty;
        }

        /// <summary>
        /// Текущая координата транспортного средства на игровой сетке.
        /// </summary>
        public GridPoint Position
        {
            get => _position;
            set => _position = value;
        }

        /// <summary>
        /// Текущее направление движения или ориентации транспортного средства.
        /// </summary>
        public Direction CurrentDirection
        {
            get => _currentDirection;
            set => _currentDirection = value;
        }

        /// <summary>
        /// Базовый интервал движения в игровых тиках (по умолчанию 2 тика на один шаг).
        /// </summary>
        public int BaseMoveIntervalTicks
        {
            get => _baseMoveIntervalTicks;
            set => _baseMoveIntervalTicks = value > 0 ? value : 1;
        }

        /// <summary>
        /// Счётчик тиков, прошедших с момента последнего перемещения машины.
        /// </summary>
        public int TicksSinceLastMove
        {
            get => _ticksSinceLastMove;
            set => _ticksSinceLastMove = value >= 0 ? value : 0;
        }

        /// <summary>
        /// Инициализирует базовое транспортное средство со значениями по умолчанию.
        /// </summary>
        protected Vehicle()
        {
            _id = Guid.NewGuid();
            _currentDirection = Direction.Right;
        }

        /// <summary>
        /// Инициализирует базовое транспортное средство с указанными параметрами.
        /// </summary>
        /// <param name="name">Название транспортного средства.</param>
        /// <param name="position">Начальная координата на сетке.</param>
        /// <param name="currentDirection">Начальное направление движения.</param>
        /// <param name="baseMoveIntervalTicks">Базовый интервал перемещения в тиках.</param>
        protected Vehicle(
            string name,
            GridPoint position,
            Direction currentDirection = Direction.Right,
            int baseMoveIntervalTicks = 2)
        {
            _id = Guid.NewGuid();
            _name = name ?? string.Empty;
            _position = position;
            _currentDirection = currentDirection;
            BaseMoveIntervalTicks = baseMoveIntervalTicks;
        }

        /// <summary>
        /// Возвращает эффективный интервал движения (в тиках) с учётом текущей тактической обстановки.
        /// По умолчанию возвращает <see cref="BaseMoveIntervalTicks"/>.
        /// </summary>
        /// <param name="grid">Игровая сетка уровня.</param>
        /// <param name="targetPos">Координата целевой точки или преследуемой машины.</param>
        /// <returns>Количество тиков, необходимое для совершения очередного шага.</returns>
        public virtual int GetEffectiveMoveInterval(GameGrid grid, GridPoint targetPos)
        {
            return BaseMoveIntervalTicks;
        }

        /// <summary>
        /// Проверяет таймер скорости, определяет следующую клетку маршрута и выполняет перемещение,
        /// если целевая клетка проходима, не занята другим врагом и не перекрыта устройством трафика.
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств управления трафиком на карте.</param>
        /// <param name="occupiedByOtherEnemies">Множество клеток, уже занятых другими врагами.</param>
        /// <param name="targetPos">Целевая позиция (финиш для игрока или позиция игрока для врагов).</param>
        /// <returns>Новая позиция транспортного средства при успешном ходе, либо <c>null</c>, если машина осталась на месте.</returns>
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

        /// <summary>
        /// Вычисляет следующую желаемую клетку для перемещения согласно логике конкретного типа транспорта.
        /// </summary>
        /// <param name="grid">Активная игровая сетка.</param>
        /// <param name="devices">Список устройств управления трафиком на карте.</param>
        /// <param name="targetPos">Целевая координата маршрута или преследования.</param>
        /// <returns>Координата следующей клетки или <c>null</c>, если движение невозможно.</returns>
        protected abstract GridPoint? CalculateNextStep(
            GameGrid grid,
            IReadOnlyList<TrafficDevice> devices,
            GridPoint targetPos);

        /// <summary>
        /// Создаёт глубокую копию транспортного средства для запуска новой игровой сессии.
        /// </summary>
        /// <returns>Новый независимый экземпляр наследника <see cref="Vehicle"/>.</returns>
        public abstract Vehicle Clone();

        /// <summary>
        /// Копирует базовое состояние транспортного средства в указанный экземпляр.
        /// </summary>
        /// <typeparam name="T">Конкретный тип транспортного средства.</typeparam>
        /// <param name="target">Экземпляр-приёмник, в который переносятся свойства.</param>
        /// <returns>Заполненный экземпляр <paramref name="target"/>.</returns>
        protected T CopyBaseStateTo<T>(T target) where T : Vehicle
        {
            target.Id = Id;
            target.Name = Name;
            target.Position = Position;
            target.CurrentDirection = CurrentDirection;
            target.BaseMoveIntervalTicks = BaseMoveIntervalTicks;
            target.TicksSinceLastMove = TicksSinceLastMove;
            return target;
        }

        /// <summary>
        /// Собирает множество координат всех клеток, на которых установлены устройства,
        /// запрещающие проезд данному транспортному средству.
        /// </summary>
        /// <param name="devices">Список устройств трафика.</param>
        /// <returns>Набор заблокированных координат <see cref="GridPoint"/>.</returns>
        protected HashSet<GridPoint> CollectBlockedCells(IReadOnlyList<TrafficDevice> devices)
        {
            HashSet<GridPoint> blocked = new HashSet<GridPoint>();

            foreach (TrafficDevice device in devices)
            {
                if (!device.CanPass(this))
                {
                    blocked.Add(device.Position);
                }
            }

            return blocked;
        }

        /// <summary>
        /// Проверяет, находится ли на указанной клетке устройство трафика, запрещающее проезд.
        /// </summary>
        /// <param name="devices">Список устройств трафика.</param>
        /// <param name="cell">Проверяемая координата клетки.</param>
        /// <returns><c>true</c>, если на клетке есть блокирующее устройство; иначе <c>false</c>.</returns>
        protected bool IsBlockedByDevice(IReadOnlyList<TrafficDevice> devices, GridPoint cell)
        {
            foreach (TrafficDevice device in devices)
            {
                if (device.Position == cell && !device.CanPass(this))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Обновляет направление <see cref="CurrentDirection"/> по вектору перемещения между двумя соседними клетками.
        /// </summary>
        /// <param name="from">Предыдущая позиция.</param>
        /// <param name="to">Новая позиция.</param>
        protected void UpdateDirection(GridPoint from, GridPoint to)
        {
            int deltaX = to.X - from.X;
            int deltaY = to.Y - from.Y;

            if (deltaX > 0)
            {
                CurrentDirection = Direction.Right;
            }
            else if (deltaX < 0)
            {
                CurrentDirection = Direction.Left;
            }
            else if (deltaY > 0)
            {
                CurrentDirection = Direction.Down;
            }
            else if (deltaY < 0)
            {
                CurrentDirection = Direction.Up;
            }
        }
    }
}
