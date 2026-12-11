using System.Text.Json.Serialization;
using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;

namespace TrafficSimulator.Code.Domain.Devices
{
    /// <summary>
    /// Абстрактный базовый класс для устройств управления дорожным трафиком,
    /// размещаемых на клетках игровой сетки (светофоры, выдвижные барьеры).
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
    [JsonDerivedType(typeof(TrafficLight), "light")]
    [JsonDerivedType(typeof(RetractableBollard), "bollard")]
    public abstract class TrafficDevice
    {
        private Guid _id;
        private GridPoint _position;
        private bool _isBlocking;

        /// <summary>
        /// Уникальный идентификатор устройства.
        /// </summary>
        public Guid Id
        {
            get => _id;
            set => _id = value;
        }

        /// <summary>
        /// Координата клетки сетки, на которой установлено устройство.
        /// </summary>
        public GridPoint Position
        {
            get => _position;
            set => _position = value;
        }

        /// <summary>
        /// Признак того, что устройство в данный момент блокирует проезд транспорта.
        /// </summary>
        public bool IsBlocking
        {
            get => _isBlocking;
            set => _isBlocking = value;
        }

        /// <summary>
        /// Инициализирует базовое устройство трафика со сгенерированным идентификатором.
        /// </summary>
        protected TrafficDevice()
        {
            _id = Guid.NewGuid();
        }

        /// <summary>
        /// Инициализирует базовое устройство трафика в указанной позиции и состоянии.
        /// </summary>
        /// <param name="position">Координата установки устройства на сетке.</param>
        /// <param name="isBlocking">Начальное состояние блокировки проезда.</param>
        protected TrafficDevice(GridPoint position, bool isBlocking = false)
        {
            _id = Guid.NewGuid();
            _position = position;
            _isBlocking = isBlocking;
        }

        /// <summary>
        /// Переключает состояние устройства (по умолчанию инвертирует флаг <see cref="IsBlocking"/>).
        /// </summary>
        public virtual void Toggle()
        {
            IsBlocking = !IsBlocking;
        }

        /// <summary>
        /// Обновляет внутреннее состояние и таймеры устройства на каждом игровом тике.
        /// </summary>
        public virtual void OnTick()
        {
        }

        /// <summary>
        /// Определяет, разрешён ли проезд указанному транспортному средству через клетку с устройством.
        /// </summary>
        /// <param name="vehicle">Транспортное средство, пытающееся заехать на клетку.</param>
        /// <returns><c>true</c>, если проезд открыт; иначе <c>false</c>.</returns>
        public abstract bool CanPass(Vehicle vehicle);

        /// <summary>
        /// Создаёт независимую копию устройства для изолированной игровой сессии.
        /// </summary>
        /// <returns>Новый экземпляр наследника <see cref="TrafficDevice"/> с тем же состоянием.</returns>
        public abstract TrafficDevice Clone();
    }
}
