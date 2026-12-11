using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;

namespace TrafficSimulator.Code.Domain.Devices
{
    /// <summary>
    /// Управляемый светофор: в зелёном состоянии (<see cref="TrafficDevice.IsBlocking"/> == <c>false</c>)
    /// пропускает весь транспорт, в красном (<c>true</c>) — запрещает проезд всем машинам.
    /// </summary>
    public class TrafficLight : TrafficDevice
    {
        /// <summary>
        /// Инициализирует новый экземпляр светофора в открытом (зелёном) состоянии.
        /// </summary>
        public TrafficLight()
            : base()
        {
        }

        /// <summary>
        /// Инициализирует новый экземпляр светофора в заданной клетке и состоянии.
        /// </summary>
        /// <param name="position">Координата установки светофора на сетке.</param>
        /// <param name="isBlocking">Начальное состояние: <c>true</c> — красный свет, <c>false</c> — зелёный свет.</param>
        public TrafficLight(GridPoint position, bool isBlocking = false)
            : base(position, isBlocking)
        {
        }

        /// <summary>
        /// Проверяет, разрешён ли проезд через светофор для указанного транспортного средства.
        /// </summary>
        /// <param name="vehicle">Транспортное средство, приближающееся к светофору.</param>
        /// <returns><c>true</c>, если горит зелёный свет (<see cref="TrafficDevice.IsBlocking"/> == <c>false</c>); иначе <c>false</c>.</returns>
        public override bool CanPass(Vehicle vehicle)
        {
            return !IsBlocking;
        }

        /// <summary>
        /// Создаёт глубокую копию светофора с сохранением идентификатора, позиции и текущего сигнала.
        /// </summary>
        /// <returns>Новый экземпляр <see cref="TrafficLight"/>.</returns>
        public override TrafficDevice Clone()
        {
            return new TrafficLight
            {
                Id = Id,
                Position = Position,
                IsBlocking = IsBlocking
            };
        }
    }
}
