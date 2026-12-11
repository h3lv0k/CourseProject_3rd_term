using TrafficSimulator.Code.Storage;

namespace TrafficSimulator.Code.Domain.Structs
{
    /// <summary>
    /// Хранит итоговую статистику успешного прохождения миссии для таблицы рекордов.
    /// </summary>
    public struct MissionStats : IEntity
    {
        /// <summary>
        /// Уникальный идентификатор записи о прохождении миссии.
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Строковый идентификатор пройденного уровня.
        /// </summary>
        public string LevelId { get; set; }

        /// <summary>
        /// Название пройденного уровня на момент завершения миссии.
        /// </summary>
        public string LevelTitle { get; set; }

        /// <summary>
        /// Количество игровых тиков, затраченных на достижение точки финиша.
        /// </summary>
        public int TicksElapsed { get; set; }

        /// <summary>
        /// Количество переключений устройств управления трафиком, выполненных игроком.
        /// </summary>
        public int SwitchesUsed { get; set; }

        /// <summary>
        /// Итоговый ранг прохождения миссии (например, <c>S</c>, <c>A</c> или <c>B</c>).
        /// </summary>
        public string Rank { get; set; }

        /// <summary>
        /// Дата и время завершения миссии (в формате UTC).
        /// </summary>
        public DateTime CompletedAt { get; set; }

        /// <summary>
        /// Инициализирует структуру <see cref="MissionStats"/> значениями по умолчанию.
        /// </summary>
        public MissionStats()
        {
            Id = Guid.NewGuid();
            LevelId = string.Empty;
            LevelTitle = string.Empty;
            TicksElapsed = 0;
            SwitchesUsed = 0;
            Rank = string.Empty;
            CompletedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Инициализирует структуру <see cref="MissionStats"/> указанными данными о прохождении миссии.
        /// </summary>
        /// <param name="id">Уникальный идентификатор записи.</param>
        /// <param name="levelId">Идентификатор пройденного уровня.</param>
        /// <param name="levelTitle">Название пройденного уровня.</param>
        /// <param name="ticksElapsed">Затраченное количество тиков.</param>
        /// <param name="switchesUsed">Количество переключений устройств трафика.</param>
        /// <param name="rank">Присвоенный ранг прохождения.</param>
        /// <param name="completedAt">Дата и время завершения миссии.</param>
        public MissionStats(
            Guid id,
            string levelId,
            string levelTitle,
            int ticksElapsed,
            int switchesUsed,
            string rank,
            DateTime completedAt)
        {
            Id = id;
            LevelId = levelId;
            LevelTitle = levelTitle;
            TicksElapsed = ticksElapsed;
            SwitchesUsed = switchesUsed;
            Rank = rank;
            CompletedAt = completedAt;
        }
    }
}
