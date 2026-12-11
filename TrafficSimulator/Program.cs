using TrafficSimulator.Code.Domain.Levels;
using TrafficSimulator.Code.Domain.Structs;
using TrafficSimulator.Code.Services;
using TrafficSimulator.Code.Storage;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Регистрация сервисов Razor-компонентов и режима Interactive Server.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Регистрация потокобезопасных файловых репозиториев как Singleton.
string dataDirectory = Path.Combine(builder.Environment.ContentRootPath, "Data");
builder.Services.AddSingleton<IRepository<GameLevel>>(
    _ => new JsonFileRepository<GameLevel>(Path.Combine(dataDirectory, "levels.json")));
builder.Services.AddSingleton<IRepository<MissionStats>>(
    _ => new JsonFileRepository<MissionStats>(Path.Combine(dataDirectory, "records.json")));

// Регистрация игрового движка как Scoped (изолированная сессия для каждой вкладки браузера).
builder.Services.AddScoped<SimulationEngine>();

WebApplication app = builder.Build();

// Инициализация стартовых уровней при первом запуске приложения.
using (IServiceScope scope = app.Services.CreateScope())
{
    IRepository<GameLevel> levelRepository = scope.ServiceProvider.GetRequiredService<IRepository<GameLevel>>();
    await DefaultLevelsSeeder.SeedAsync(levelRepository);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();
app.MapStaticAssets();

// Подключение корневого компонента Blazor из пространства имён Code/Visual/.
app.MapRazorComponents<TrafficSimulator.Code.Visual.App>()
    .AddInteractiveServerRenderMode();

app.Run();
