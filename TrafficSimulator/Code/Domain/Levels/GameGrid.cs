using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Structs;

namespace TrafficSimulator.Code.Domain.Levels
{
    /// <summary>
    /// Представляет двумерную игровую сетку карты (по умолчанию 12×12) и предоставляет алгоритмы
    /// проверки проходимости, прямой видимости и поиска кратчайшего пути (BFS).
    /// </summary>
    public class GameGrid
    {
        /// <summary>
        /// Размер сетки по умолчанию (ширина и высота в клетках).
        /// </summary>
        public const int DefaultSize = 12;

        private readonly CellType[,] _cells;

        /// <summary>
        /// Ширина сетки в клетках (количество столбцов).
        /// </summary>
        public int Width { get; }

        /// <summary>
        /// Высота сетки в клетках (количество строк).
        /// </summary>
        public int Height { get; }

        /// <summary>
        /// Двумерный массив типов клеток сетки, индексируемый как <c>[x, y]</c>.
        /// </summary>
        public CellType[,] Cells => _cells;

        /// <summary>
        /// Инициализирует новую игровую сетку указанного размера, заполненную клетками <see cref="CellType.Empty"/>.
        /// </summary>
        /// <param name="width">Ширина сетки в клетках (по умолчанию 12).</param>
        /// <param name="height">Высота сетки в клетках (по умолчанию 12).</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Выбрасывается, если ширина или высота меньше или равна нулю.
        /// </exception>
        public GameGrid(int width = DefaultSize, int height = DefaultSize)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Ширина сетки должна быть положительной.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Высота сетки должна быть положительной.");
            }

            Width = width;
            Height = height;
            _cells = new CellType[width, height];
        }

        /// <summary>
        /// Инициализирует игровую сетку на основе переданного двумерного массива клеток.
        /// </summary>
        /// <param name="cells">Двумерный массив клеток <c>[x, y]</c>.</param>
        /// <exception cref="ArgumentNullException">Выбрасывается, если массив равен <c>null</c>.</exception>
        public GameGrid(CellType[,] cells)
        {
            ArgumentNullException.ThrowIfNull(cells);

            Width = cells.GetLength(0);
            Height = cells.GetLength(1);
            _cells = (CellType[,])cells.Clone();
        }

        /// <summary>
        /// Проверяет, находится ли указанная точка в пределах границ сетки.
        /// </summary>
        /// <param name="p">Проверяемая координата сетки.</param>
        /// <returns><c>true</c>, если точка внутри границ сетки; иначе <c>false</c>.</returns>
        public bool IsInside(GridPoint p)
        {
            return p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;
        }

        /// <summary>
        /// Проверяет, является ли указанная клетка проезжей частью (дорога, старт или финиш).
        /// </summary>
        /// <param name="p">Проверяемая координата сетки.</param>
        /// <returns><c>true</c>, если клетка находится внутри сетки и не является стеной (<see cref="CellType.Empty"/>); иначе <c>false</c>.</returns>
        public bool IsRoad(GridPoint p)
        {
            return IsInside(p) && _cells[p.X, p.Y] != CellType.Empty;
        }

        /// <summary>
        /// Проверяет наличие прямой видимости между двумя точками по горизонтали или вертикали
        /// без стен и заблокированных устройств между ними.
        /// </summary>
        /// <param name="a">Начальная точка наблюдения.</param>
        /// <param name="b">Целевая точка наблюдения.</param>
        /// <param name="blockedCells">Набор координат с активными блокирующими устройствами (может быть пустым или <c>null</c>).</param>
        /// <returns><c>true</c>, если точки лежат на одной оси и между ними нет препятствий; иначе <c>false</c>.</returns>
        public bool HasLineOfSight(GridPoint a, GridPoint b, HashSet<GridPoint>? blockedCells = null)
        {
            if (!IsRoad(a) || !IsRoad(b))
            {
                return false;
            }

            if (a.X != b.X && a.Y != b.Y)
            {
                return false;
            }

            if (a == b)
            {
                return true;
            }

            int stepX = Math.Sign(b.X - a.X);
            int stepY = Math.Sign(b.Y - a.Y);

            GridPoint current = new GridPoint(a.X + stepX, a.Y + stepY);
            while (current != b)
            {
                if (!IsRoad(current))
                {
                    return false;
                }

                if (blockedCells != null && blockedCells.Contains(current))
                {
                    return false;
                }

                current = new GridPoint(current.X + stepX, current.Y + stepY);
            }

            return true;
        }

        /// <summary>
        /// Находит кратчайший проходимый путь между двумя точками сетки с помощью поиска в ширину (BFS).
        /// </summary>
        /// <param name="from">Стартовая клетка маршрута.</param>
        /// <param name="to">Целевая клетка маршрута.</param>
        /// <param name="blockedCells">Необязательное множество временно заблокированных клеток (например, закрытых светофоров и барьеров).</param>
        /// <returns>
        /// Список точек маршрута от <paramref name="from"/> до <paramref name="to"/> включительно,
        /// либо пустой список, если маршрут не существует.
        /// </returns>
        public List<GridPoint> FindPathBfs(GridPoint from, GridPoint to, HashSet<GridPoint>? blockedCells = null)
        {
            if (!IsRoad(from) || !IsRoad(to))
            {
                return new List<GridPoint>();
            }

            if (blockedCells != null && blockedCells.Contains(to))
            {
                return new List<GridPoint>();
            }

            if (from == to)
            {
                return new List<GridPoint> { from };
            }

            Queue<GridPoint> queue = new Queue<GridPoint>();
            Dictionary<GridPoint, GridPoint> parents = new Dictionary<GridPoint, GridPoint>();
            HashSet<GridPoint> visited = new HashSet<GridPoint>();

            Direction[] directions =
            {
                Direction.Up,
                Direction.Right,
                Direction.Down,
                Direction.Left
            };

            queue.Enqueue(from);
            visited.Add(from);

            while (queue.Count > 0)
            {
                GridPoint current = queue.Dequeue();

                foreach (Direction dir in directions)
                {
                    GridPoint next = current.GetAdjacent(dir);

                    if (!IsRoad(next) || visited.Contains(next))
                    {
                        continue;
                    }

                    if (blockedCells != null && blockedCells.Contains(next))
                    {
                        continue;
                    }

                    visited.Add(next);
                    parents[next] = current;

                    if (next == to)
                    {
                        return ReconstructPath(parents, from, to);
                    }

                    queue.Enqueue(next);
                }
            }

            return new List<GridPoint>();
        }

        /// <summary>
        /// Восстанавливает последовательность клеток маршрута от начала до цели по словарю предков.
        /// </summary>
        /// <param name="parents">Словарь переходов «клетка -> предыдущая клетка».</param>
        /// <param name="from">Начальная точка маршрута.</param>
        /// <param name="to">Конечная точка маршрута.</param>
        /// <returns>Упорядоченный список точек от <paramref name="from"/> до <paramref name="to"/>.</returns>
        private static List<GridPoint> ReconstructPath(Dictionary<GridPoint, GridPoint> parents, GridPoint from, GridPoint to)
        {
            List<GridPoint> path = new List<GridPoint>();
            GridPoint step = to;

            while (step != from)
            {
                path.Add(step);
                step = parents[step];
            }

            path.Add(from);
            path.Reverse();
            return path;
        }
    }
}
