using TrafficSimulator.Code.Domain.Enums;

namespace TrafficSimulator.Code.Domain.Structs
{
    /// <summary>
    /// Представляет дискретную координату клетки на двумерной игровой сетке.
    /// </summary>
    public struct GridPoint : IEquatable<GridPoint>
    {
        /// <summary>
        /// Горизонтальная координата клетки (индекс столбца, начиная с 0).
        /// </summary>
        public int X { get; set; }

        /// <summary>
        /// Вертикальная координата клетки (индекс строки, начиная с 0).
        /// </summary>
        public int Y { get; set; }

        /// <summary>
        /// Инициализирует новую точку сетки с заданными координатами.
        /// </summary>
        /// <param name="x">Горизонтальная координата (столбец).</param>
        /// <param name="y">Вертикальная координата (строка).</param>
        public GridPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// Вычисляет манхэттенское расстояние между текущей точкой и указанной целевой точкой.
        /// </summary>
        /// <param name="other">Другая точка на сетке, до которой вычисляется расстояние.</param>
        /// <returns>Сумма модулей разностей координат по осям X и Y.</returns>
        public readonly int CalculateManhattanDistance(GridPoint other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
        }

        /// <summary>
        /// Возвращает соседнюю точку сетки в указанном направлении движения.
        /// </summary>
        /// <param name="dir">Направление смещения относительно текущей клетки.</param>
        /// <returns>Новая структура <see cref="GridPoint"/> с координатами соседней клетки.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Выбрасывается, если передано недопустимое значение перечисления <see cref="Direction"/>.
        /// </exception>
        public readonly GridPoint GetAdjacent(Direction dir)
        {
            return dir switch
            {
                Direction.Up => new GridPoint(X, Y - 1),
                Direction.Down => new GridPoint(X, Y + 1),
                Direction.Left => new GridPoint(X - 1, Y),
                Direction.Right => new GridPoint(X + 1, Y),
                _ => throw new ArgumentOutOfRangeException(nameof(dir), dir, "Неизвестное направление движения.")
            };
        }

        /// <summary>
        /// Определяет, совпадает ли текущая точка сетки с другой точкой по координатам X и Y.
        /// </summary>
        /// <param name="other">Точка сетки для сравнения.</param>
        /// <returns><c>true</c>, если координаты обеих точек равны; иначе <c>false</c>.</returns>
        public readonly bool Equals(GridPoint other)
        {
            return X == other.X && Y == other.Y;
        }

        /// <summary>
        /// Определяет, равен ли текущий экземпляр указанному объекту.
        /// </summary>
        /// <param name="obj">Объект для сравнения с текущей точкой сетки.</param>
        /// <returns><c>true</c>, если объект является <see cref="GridPoint"/> с такими же координатами; иначе <c>false</c>.</returns>
        public readonly override bool Equals(object? obj)
        {
            return obj is GridPoint other && Equals(other);
        }

        /// <summary>
        /// Возвращает хеш-код текущей точки сетки на основе её координат.
        /// </summary>
        /// <returns>Целочисленный хеш-код пары координат <see cref="X"/> и <see cref="Y"/>.</returns>
        public readonly override int GetHashCode()
        {
            return HashCode.Combine(X, Y);
        }

        /// <summary>
        /// Возвращает строковое представление координат точки сетки.
        /// </summary>
        /// <returns>Строка вида <c>(X, Y)</c>.</returns>
        public readonly override string ToString()
        {
            return $"({X}, {Y})";
        }

        /// <summary>
        /// Сравнивает две точки сетки на равенство координат.
        /// </summary>
        /// <param name="left">Левая точка для сравнения.</param>
        /// <param name="right">Правая точка для сравнения.</param>
        /// <returns><c>true</c>, если координаты точек совпадают; иначе <c>false</c>.</returns>
        public static bool operator ==(GridPoint left, GridPoint right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// Сравнивает две точки сетки на неравенство координат.
        /// </summary>
        /// <param name="left">Левая точка для сравнения.</param>
        /// <param name="right">Правая точка для сравнения.</param>
        /// <returns><c>true</c>, если координаты точек различаются; иначе <c>false</c>.</returns>
        public static bool operator !=(GridPoint left, GridPoint right)
        {
            return !left.Equals(right);
        }
    }
}
