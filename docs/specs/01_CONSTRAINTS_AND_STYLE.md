# 01. Технические ограничения и стандарты кодирования

## 1. Стек технологий (строгие ограничения)
- **Язык программирования:** исключительно C# (.NET 8 / .NET 9).
- **Тип приложения:** веб-приложение ASP.NET Core Blazor (шаблон Blazor Web App, Interactive Server).
- **Среда разработки:** Microsoft Visual Studio 2022/2026.
- **ЗАПРЕТ НА ДРУГИЕ ЯЗЫКИ:** Категорически запрещено создавать `.js` файлы и использовать `IJSRuntime` / JS Interop. Вся логика, таймеры, обработка кликов и анимация перестроения сетки выполняются на C# и CSS.
- **Хранилище данных:** Файловое хранилище JSON (`System.Text.Json`) с сохранением файлов в папку `Data/` внутри директории приложения.

## 2. Структура файлов и правила ООП
- **Правило одного файла:** Каждый публичный класс, абстрактный класс, интерфейс, структура (`struct`), перечисление (`enum`) и класс исключения обязан находиться в отдельном `.cs` файле, имя которого строго совпадает с именем типа (например, `TrafficLight.cs` -> `public class TrafficLight`).
- **Обязательные конструкции C# в коде:**
  1. Классы и модификаторы доступа (`private`, `protected`, `public`, `internal`) для демонстрации инкапсуляции.
  2. Минимум 2 структуры (`struct`).
  3. Минимум 2 абстрактных класса (`abstract`) с виртуальными (`virtual`) и переопределёнными (`override`) методами.
  4. Наследование и полиморфизм при работе с коллекциями базовых типов.
  5. Обобщения (`Generics`) с ограничениями типов (`where T : ...`).
  6. Обработка исключений (`try-catch-finally`) и собственный класс исключения, унаследованный от `Exception`.

## 3. Стиль оформления кода (Code Style)
- Отступы: 4 пробела.
- Именование:
  - Классы, структуры, интерфейсы, перечисления, методы, свойства: `PascalCase`.
  - Интерфейсы начинаются с префикса `I` (`IRepository<T>`).
  - Приватные поля: `_camelCase`.
  - Локальные переменные и параметры методов: `camelCase`.
- **Документирование:** Каждый класс, структура, интерфейс, перечисление, конструктор, свойство и метод должен иметь XML-комментарий (`/// <summary>...</summary>`, `<param>`, `<returns>`) на русском языке.
- **Простота архитектуры:** Не использовать сторонние NuGet-пакеты (MediatR, AutoMapper и т.д.). Код должен быть прозрачным, читаемым и легко объяснимым на защите.

## 4. Структура папок проекта (единый проект ASP.NET Core Blazor Web App)
Весь исходный код приложения организован внутри папки `Code/` (за исключением стандартных входных файлов проекта `Program.cs` и папки статических ресурсов `wwwroot/`):

- `Program.cs` — точка входа, регистрация сервисов (`Singleton` для репозиториев, `Scoped` для `SimulationEngine`), инициализация `DefaultLevelsSeeder`, подключение `MapRazorComponents<App>().AddInteractiveServerRenderMode()`.
- `wwwroot/css/app.css` — единый файл стилей для выбранной визуальной темы (`04A` — GPS-радар).
- `Code/`
  - `Domain/` — доменная модель (ядро ООП, не зависит от UI):
    - `Enums/` (`CellType.cs`, `Direction.cs`, `GameStatus.cs`)
    - `Structs/` (`GridPoint.cs`, `MissionStats.cs`)
    - `Vehicles/` (`Vehicle.cs`, `TargetVehicle.cs`, `PatrolEnemy.cs`, `InterceptorEnemy.cs`)
    - `Devices/` (`TrafficDevice.cs`, `TrafficLight.cs`, `RetractableBollard.cs`)
    - `Levels/` (`GameGrid.cs`, `GameLevel.cs`)
    - `Exceptions/` (`LevelValidationException.cs`)
  - `Storage/` — слой постоянного хранения данных:
    - `IEntity.cs`, `IRepository.cs`, `JsonFileRepository.cs`, `DefaultLevelsSeeder.cs`
  - `Services/` — игровой движок:
    - `SimulationEngine.cs`
  - `Visual/` — визуальная оболочка Blazor (Razor-компоненты):
    - `App.razor`, `Routes.razor`, `_Imports.razor`
    - `Layout/MainLayout.razor`
    - `Pages/` (`Home.razor`, `PlayLevel.razor`, `LevelEditor.razor`)

### Правила подключения визуала из `Code/Visual/`
1. В `Program.cs` корневой компонент указывается через пространство имён папки визуала: `app.MapRazorComponents<TrafficSimulator.Code.Visual.App>().AddInteractiveServerRenderMode();` (с подстановкой актуального имени сборки вместо `TrafficSimulator`).
2. В `Code/Visual/Routes.razor` указывается `AppAssembly="typeof(Program).Assembly"`.
3. В `Code/Visual/_Imports.razor` должны быть импортированы все пространства имён из `Code.Domain.*`, `Code.Storage`, `Code.Services`, а также `@using Microsoft.AspNetCore.Components.Web` для корректной работы `@rendermode InteractiveServer`.