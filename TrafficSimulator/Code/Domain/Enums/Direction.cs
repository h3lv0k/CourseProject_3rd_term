namespace TrafficSimulator.Code.Domain.Enums
{
    /// <summary>
    /// Определяет возможные направления движения транспортных средств по сетке (по четырём сторонам).
    /// </summary>
    public enum Direction
    {
        /// <summary>
        /// Движение вверх (уменьшение координаты Y).
        /// </summary>
        Up = 0,

        /// <summary>
        /// Движение вниз (увеличение координаты Y).
        /// </summary>
        Down = 1,

        /// <summary>
        /// Движение влево (уменьшение координаты X).
        /// </summary>
        Left = 2,

        /// <summary>
        /// Движение вправо (увеличение координаты X).
        /// </summary>
        Right = 3
    }
}
