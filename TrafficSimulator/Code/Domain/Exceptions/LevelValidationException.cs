namespace TrafficSimulator.Code.Domain.Exceptions
{
    /// <summary>
    /// Исключение, возникающее при нарушении правил валидации карты уровня
    /// (отсутствие точки старта, точки финиша или проходимого маршрута между ними).
    /// </summary>
    public class LevelValidationException : Exception
    {
        /// <summary>
        /// Инициализирует новый экземпляр исключения <see cref="LevelValidationException"/> без сообщения об ошибке.
        /// </summary>
        public LevelValidationException()
        {
        }

        /// <summary>
        /// Инициализирует новый экземпляр исключения <see cref="LevelValidationException"/> с указанным сообщением об ошибке.
        /// </summary>
        /// <param name="message">Сообщение, описывающее причину ошибки валидации уровня.</param>
        public LevelValidationException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// Инициализирует новый экземпляр исключения <see cref="LevelValidationException"/> с сообщением об ошибке
        /// и ссылкой на внутреннее исключение, ставшее причиной данного исключения.
        /// </summary>
        /// <param name="message">Сообщение, описывающее причину ошибки валидации уровня.</param>
        /// <param name="innerException">Внутреннее исключение, вызвавшее текущую ошибку.</param>
        public LevelValidationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
