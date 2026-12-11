namespace TrafficSimulator.Code.Storage
{
    /// <summary>
    /// Обобщённый контракт асинхронного репозитория для CRUD-операций над сущностями.
    /// </summary>
    /// <typeparam name="T">Тип сущности, реализующий интерфейс <see cref="IEntity"/>.</typeparam>
    public interface IRepository<T> where T : IEntity
    {
        /// <summary>
        /// Асинхронно возвращает все сущности из хранилища.
        /// </summary>
        /// <returns>Список всех сохранённых сущностей типа <typeparamref name="T"/>.</returns>
        Task<List<T>> GetAllAsync();

        /// <summary>
        /// Асинхронно добавляет новую сущность в хранилище.
        /// </summary>
        /// <param name="entity">Добавляемый экземпляр сущности.</param>
        /// <returns>Задача, представляющая асинхронную операцию сохранения.</returns>
        Task AddAsync(T entity);

        /// <summary>
        /// Асинхронно обновляет существующую сущность, удовлетворяющую заданному предикату.
        /// </summary>
        /// <param name="entity">Новое состояние сущности.</param>
        /// <param name="predicate">Условие поиска обновляемой записи.</param>
        /// <returns>Задача, представляющая асинхронную операцию обновления.</returns>
        Task UpdateAsync(T entity, Func<T, bool> predicate);

        /// <summary>
        /// Асинхронно удаляет все сущности, удовлетворяющие заданному предикату.
        /// </summary>
        /// <param name="predicate">Условие отбора удаляемых записей.</param>
        /// <returns>Задача, представляющая асинхронную операцию удаления.</returns>
        Task DeleteAsync(Func<T, bool> predicate);
    }
}
