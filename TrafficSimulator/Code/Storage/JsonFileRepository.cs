using System.Text.Json;

namespace TrafficSimulator.Code.Storage
{
    /// <summary>
    /// Потокобезопасное файловое хранилище сущностей в формате JSON на базе <see cref="System.Text.Json"/>
    /// и блокировки <see cref="SemaphoreSlim"/>.
    /// </summary>
    /// <typeparam name="T">Тип хранимых сущностей, реализующий <see cref="IEntity"/>.</typeparam>
    public class JsonFileRepository<T> : IRepository<T> where T : IEntity
    {
        private readonly string _filePath;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);
        private readonly JsonSerializerOptions _jsonOptions;

        /// <summary>
        /// Инициализирует новый экземпляр файлового JSON-репозитория по указанному пути.
        /// </summary>
        /// <param name="filePath">Путь к JSON-файлу хранилища (например, <c>Data/levels.json</c>).</param>
        /// <exception cref="ArgumentException">Выбрасывается, если путь к файлу пуст или состоит из пробелов.</exception>
        public JsonFileRepository(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Путь к файлу хранилища не может быть пустым.", nameof(filePath));
            }

            _filePath = filePath;
            _jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            EnsureDirectoryExists();
        }

        /// <summary>
        /// Асинхронно считывает все сущности из JSON-файла с потокобезопасной блокировкой.
        /// </summary>
        /// <returns>Список сущностей, либо пустой список, если файл ещё не создан.</returns>
        public async Task<List<T>> GetAllAsync()
        {
            await _semaphore.WaitAsync();
            try
            {
                return await ReadAllInternalAsync();
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// Асинхронно добавляет сущность в JSON-файл с потокобезопасной блокировкой.
        /// </summary>
        /// <param name="entity">Добавляемая сущность.</param>
        /// <returns>Задача, представляющая операцию записи.</returns>
        public async Task AddAsync(T entity)
        {
            await _semaphore.WaitAsync();
            try
            {
                List<T> items = await ReadAllInternalAsync();
                items.Add(entity);
                await WriteAllInternalAsync(items);
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// Асинхронно заменяет первую найденную по предикату сущность и сохраняет изменения на диск.
        /// </summary>
        /// <param name="entity">Обновлённый экземпляр сущности.</param>
        /// <param name="predicate">Предикат поиска целевой записи.</param>
        /// <returns>Задача, представляющая операцию обновления.</returns>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="predicate"/> равен <c>null</c>.</exception>
        public async Task UpdateAsync(T entity, Func<T, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            await _semaphore.WaitAsync();
            try
            {
                List<T> items = await ReadAllInternalAsync();
                int index = items.FindIndex(item => predicate(item));
                if (index >= 0)
                {
                    items[index] = entity;
                    await WriteAllInternalAsync(items);
                }
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// Асинхронно удаляет все записи, удовлетворяющие предикату, и сохраняет обновлённый файл.
        /// </summary>
        /// <param name="predicate">Условие отбора удаляемых записей.</param>
        /// <returns>Задача, представляющая операцию удаления.</returns>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="predicate"/> равен <c>null</c>.</exception>
        public async Task DeleteAsync(Func<T, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            await _semaphore.WaitAsync();
            try
            {
                List<T> items = await ReadAllInternalAsync();
                int removedCount = items.RemoveAll(item => predicate(item));
                if (removedCount > 0)
                {
                    await WriteAllInternalAsync(items);
                }
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// Считывает и десериализует список сущностей из файла без захвата семафора.
        /// </summary>
        /// <returns>Десериализованный список сущностей.</returns>
        private async Task<List<T>> ReadAllInternalAsync()
        {
            if (!File.Exists(_filePath))
            {
                return new List<T>();
            }

            string json = await File.ReadAllTextAsync(_filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<T>();
            }

            return JsonSerializer.Deserialize<List<T>>(json, _jsonOptions) ?? new List<T>();
        }

        /// <summary>
        /// Сериализует и записывает список сущностей в JSON-файл без захвата семафора.
        /// </summary>
        /// <param name="items">Список сущностей для сохранения.</param>
        private async Task WriteAllInternalAsync(List<T> items)
        {
            EnsureDirectoryExists();
            string json = JsonSerializer.Serialize(items, _jsonOptions);
            await File.WriteAllTextAsync(_filePath, json);
        }

        /// <summary>
        /// Создаёт родительскую директорию для файла хранилища, если она ещё не существует.
        /// </summary>
        private void EnsureDirectoryExists()
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
