namespace TrafficSimulator.Code.Storage
{
    /// <summary>
    /// Базовый интерфейс сущности, идентифицируемой по уникальному <see cref="Guid"/>
    /// и пригодной для хранения в файловом репозитории.
    /// </summary>
    public interface IEntity
    {
        /// <summary>
        /// Уникальный идентификатор сущности.
        /// </summary>
        Guid Id { get; set; }
    }
}
