using TrafficSimulator.Code.Domain.Devices;
using TrafficSimulator.Code.Domain.Enums;
using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Domain.Vehicles;

namespace TrafficSimulator.Code.Storage
{
    /// <summary>
    /// Заполняет хранилище уровней набором из трёх стартовых сбалансированных миссий
    /// разной сложности при первом запуске приложения, если список уровней пуст.
    /// </summary>
    public static class DefaultLevelsSeeder
    {
        /// <summary>
        /// Проверяет наличие уровней в репозитории и при их отсутствии записывает три стартовые миссии.
        /// </summary>
        /// <param name="levelRepository">Репозиторий для сохранения игровых уровней.</param>
        /// <returns>Задача, представляющая асинхронную инициализацию стартовых уровней.</returns>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="levelRepository"/> равен <c>null</c>.</exception>
        public static async Task SeedAsync(IRepository<GameLevel> levelRepository)
        {
            ArgumentNullException.ThrowIfNull(levelRepository);

            List<GameLevel> existingLevels = await levelRepository.GetAllAsync();
            if (existingLevels.Count > 0)
            {
                return;
            }

            List<GameLevel> defaultLevels = CreateDefaultLevels();
            foreach (GameLevel level in defaultLevels)
            {
                level.Validate();
                await levelRepository.AddAsync(level);
            }
        }

        /// <summary>
        /// Формирует список из трёх предустановленных уровней («Легко», «Средне», «Хардкор»).
        /// </summary>
        /// <returns>Список готовых объектов <see cref="GameLevel"/>.</returns>
        private static List<GameLevel> CreateDefaultLevels()
        {
            return new List<GameLevel>
            {
                CreateEasyLevel(),
                CreateMediumLevel(),
                CreateHardcoreLevel()
            };
        }

        /// <summary>
        /// Создаёт обучающий уровень «Перекрёсток» (сложность: Легко).
        /// Игроку необходимо с помощью двух светофоров остановить патруль на пересечении главной магистрали.
        /// </summary>
        private static GameLevel CreateEasyLevel()
        {
            string[] layout =
            {
                "............",
                ".....R......",
                ".....RRRR...",
                ".....R..R...",
                ".....R..R...",
                "ARRRRRRRRRRB",
                ".....R......",
                ".....R......",
                ".....R......",
                ".....R......",
                "............",
                "............"
            };

            GameLevel level = BuildLevelFromLayout(
                title: "Перекрёсток",
                difficulty: "Легко",
                parTicks: 28,
                layout: layout);

            level.InitialEnemies.Add(new PatrolEnemy(new GridPoint(5, 1), Direction.Down));

            level.InitialDevices.Add(new TrafficLight(new GridPoint(5, 4), isBlocking: false));
            level.InitialDevices.Add(new TrafficLight(new GridPoint(5, 6), isBlocking: false));

            return level;
        }

        /// <summary>
        /// Создаёт тактический уровень «Кольцевая развязка» (сложность: Средне).
        /// Присутствуют патруль и перехватчик, а также светофоры и выдвижные барьеры для смены маршрута врага.
        /// </summary>
        private static GameLevel CreateMediumLevel()
        {
            string[] layout =
            {
                "............",
                ".RRRRRRRRRR.",
                ".R...R....R.",
                ".R...R....R.",
                "ARRRRRRRRRR.",
                "...R....R...",
                "...R....R...",
                ".RRRRRRRRRRB",
                ".R......R...",
                ".RRRRRRRR...",
                "............",
                "............"
            };

            GameLevel level = BuildLevelFromLayout(
                title: "Кольцевая развязка",
                difficulty: "Средне",
                parTicks: 34,
                layout: layout);

            level.InitialEnemies.Add(new InterceptorEnemy(new GridPoint(10, 1), Direction.Left));
            level.InitialEnemies.Add(new PatrolEnemy(new GridPoint(1, 7), Direction.Right));

            level.InitialDevices.Add(new TrafficLight(new GridPoint(8, 5), isBlocking: false));
            level.InitialDevices.Add(new TrafficLight(new GridPoint(6, 7), isBlocking: false));
            level.InitialDevices.Add(new RetractableBollard(new GridPoint(10, 3), isBlocking: false));
            level.InitialDevices.Add(new RetractableBollard(new GridPoint(3, 5), isBlocking: false));

            return level;
        }

        /// <summary>
        /// Создаёт сложный уровень «Операция «Перехват»» (сложность: Хардкор).
        /// Два перехватчика и патруль действуют в плотной городской сетке; требуется своевременное управление барьерами.
        /// </summary>
        private static GameLevel CreateHardcoreLevel()
        {
            string[] layout =
            {
                "............",
                ".RRRRRRRRRR.",
                ".R..R..R..R.",
                "ARRRRRRRRRR.",
                ".R..R..R..R.",
                ".RRRR..RRRR.",
                "....R..R....",
                ".RRRRRRRRRR.",
                ".R..R..R..R.",
                ".R..R..R..R.",
                ".RRRRRRRRRRB",
                "............"
            };

            GameLevel level = BuildLevelFromLayout(
                title: "Операция «Перехват»",
                difficulty: "Хардкор",
                parTicks: 42,
                layout: layout);

            level.InitialEnemies.Add(new InterceptorEnemy(new GridPoint(10, 1), Direction.Left));
            level.InitialEnemies.Add(new InterceptorEnemy(new GridPoint(1, 10), Direction.Right));
            level.InitialEnemies.Add(new PatrolEnemy(new GridPoint(10, 7), Direction.Left));

            level.InitialDevices.Add(new TrafficLight(new GridPoint(4, 2), isBlocking: false));
            level.InitialDevices.Add(new RetractableBollard(new GridPoint(7, 3), isBlocking: false));
            level.InitialDevices.Add(new TrafficLight(new GridPoint(4, 6), isBlocking: false));
            level.InitialDevices.Add(new RetractableBollard(new GridPoint(6, 7), isBlocking: false));
            level.InitialDevices.Add(new TrafficLight(new GridPoint(3, 10), isBlocking: false));
            level.InitialDevices.Add(new RetractableBollard(new GridPoint(7, 9), isBlocking: false));

            return level;
        }

        /// <summary>
        /// Преобразует текстовую схему карты (<c>.</c> — стена, <c>R</c> — дорога, <c>A</c> — старт, <c>B</c> — финиш)
        /// в объект <see cref="GameLevel"/> с заполненными полями <see cref="GameLevel.FlatCells"/>,
        /// <see cref="GameLevel.StartPoint"/> и <see cref="GameLevel.FinishPoint"/>.
        /// </summary>
        /// <param name="title">Название миссии.</param>
        /// <param name="difficulty">Сложность миссии.</param>
        /// <param name="parTicks">Эталонное время прохождения в тиках.</param>
        /// <param name="layout">Массив из 12 строк по 12 символов.</param>
        /// <returns>Сформированный экземпляр <see cref="GameLevel"/>.</returns>
        private static GameLevel BuildLevelFromLayout(
            string title,
            string difficulty,
            int parTicks,
            string[] layout)
        {
            const int size = GameGrid.DefaultSize;
            List<int> flatCells = new List<int>(size * size);
            GridPoint startPoint = default;
            GridPoint finishPoint = default;

            for (int y = 0; y < size; y++)
            {
                string row = layout[y];
                for (int x = 0; x < size; x++)
                {
                    CellType cell = row[x] switch
                    {
                        'R' => CellType.Road,
                        'A' => CellType.Start,
                        'B' => CellType.Finish,
                        _ => CellType.Empty
                    };

                    if (cell == CellType.Start)
                    {
                        startPoint = new GridPoint(x, y);
                    }
                    else if (cell == CellType.Finish)
                    {
                        finishPoint = new GridPoint(x, y);
                    }

                    flatCells.Add((int)cell);
                }
            }

            return new GameLevel
            {
                Id = Guid.NewGuid(),
                Title = title,
                Difficulty = difficulty,
                Width = size,
                Height = size,
                ParTicks = parTicks,
                FlatCells = flatCells,
                StartPoint = startPoint,
                FinishPoint = finishPoint
            };
        }
    }
}
