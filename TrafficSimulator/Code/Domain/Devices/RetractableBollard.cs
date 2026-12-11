using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;

namespace TrafficSimulator.Code.Domain.Devices
{
    /// <summary>
    /// Выдвижной дорожный барьер (боллард) с ограниченным временем удержания
    /// в поднятом состоянии и периодом перезарядки после опускания.
    /// </summary>
    public class RetractableBollard : TrafficDevice
    {
        private int _maxActiveTicks = 6;
        private int _remainingActiveTicks;
        private int _cooldownTicks = 4;
        private int _remainingCooldownTicks;

        /// <summary>
        /// Максимальное количество игровых тиков, в течение которых барьер остаётся поднятым.
        /// </summary>
        public int MaxActiveTicks
        {
            get => _maxActiveTicks;
            set => _maxActiveTicks = value > 0 ? value : 1;
        }

        /// <summary>
        /// Оставшееся количество тиков до автоматического опускания барьера.
        /// </summary>
        public int RemainingActiveTicks
        {
            get => _remainingActiveTicks;
            set => _remainingActiveTicks = value >= 0 ? value : 0;
        }

        /// <summary>
        /// Длительность перезарядки (в тиках) после опускания барьера.
        /// </summary>
        public int CooldownTicks
        {
            get => _cooldownTicks;
            set => _cooldownTicks = value >= 0 ? value : 0;
        }

        /// <summary>
        /// Оставшееся количество тиков до окончания перезарядки барьера.
        /// </summary>
        public int RemainingCooldownTicks
        {
            get => _remainingCooldownTicks;
            set => _remainingCooldownTicks = value >= 0 ? value : 0;
        }

        /// <summary>
        /// Инициализирует новый экземпляр выдвижного барьера в опущенном состоянии.
        /// </summary>
        public RetractableBollard()
            : base()
        {
        }

        /// <summary>
        /// Инициализирует новый экземпляр выдвижного барьера в заданной позиции сетки.
        /// </summary>
        /// <param name="position">Координата установки барьера на сетке.</param>
        /// <param name="isBlocking">Начальное состояние: <c>true</c>, если барьер поднят.</param>
        public RetractableBollard(GridPoint position, bool isBlocking = false)
            : base(position, isBlocking)
        {
            if (isBlocking)
            {
                _remainingActiveTicks = _maxActiveTicks;
            }
        }

        /// <summary>
        /// Переключает состояние барьера: поднимает его, если он опущен и перезарядка завершена,
        /// либо досрочно опускает поднятый барьер и запускает таймер перезарядки.
        /// </summary>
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

        /// <summary>
        /// Обновляет таймеры активности и перезарядки барьера на каждом тике симуляции.
        /// При истечении времени удержания автоматически опускает барьер и запускает перезарядку.
        /// </summary>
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

        /// <summary>
        /// Проверяет, разрешён ли проезд через барьер для указанного транспортного средства.
        /// </summary>
        /// <param name="vehicle">Транспортное средство, приближающееся к барьеру.</param>
        /// <returns><c>true</c>, если барьер опущен (<see cref="TrafficDevice.IsBlocking"/> == <c>false</c>); иначе <c>false</c>.</returns>
        public override bool CanPass(Vehicle vehicle)
        {
            return !IsBlocking;
        }

        /// <summary>
        /// Создаёт глубокую копию барьера со всеми параметрами и текущими таймерами.
        /// </summary>
        /// <returns>Новый экземпляр <see cref="RetractableBollard"/>.</returns>
        public override TrafficDevice Clone()
        {
            return new RetractableBollard
            {
                Id = Id,
                Position = Position,
                IsBlocking = IsBlocking,
                MaxActiveTicks = MaxActiveTicks,
                RemainingActiveTicks = RemainingActiveTicks,
                CooldownTicks = CooldownTicks,
                RemainingCooldownTicks = RemainingCooldownTicks
            };
        }
    }
}
