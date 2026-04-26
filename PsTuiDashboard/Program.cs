using PsTuiDashboard.App;
using Terminal.Gui.App;

var appContext = new AppRuntimeContext(Environment.CurrentDirectory);

var configService = new ConfigService(appContext);
var (config, configMessages) = configService.Load();

var historyService = new CommandHistoryService(appContext, configService);
var (history, historyMessages) = historyService.Load();

var snippetService = new SnippetService(appContext);
var (snippets, snippetMessages) = snippetService.Load();

var workingDirectoryService = new WorkingDirectoryService(config);
var startupMessages = new List<string>();

foreach (var message in configMessages)
{
    startupMessages.Add(message);
}

foreach (var message in historyMessages)
{
    startupMessages.Add(message);
}

foreach (var message in snippetMessages)
{
    startupMessages.Add(message);
}

if (!workingDirectoryService.TryInitialize(out var workingDirectoryMessage) && !string.IsNullOrWhiteSpace(workingDirectoryMessage))
{
    startupMessages.Add(workingDirectoryMessage);
}

using (IApplication app = Application.Create().Init())
{
    using var mainWindow = new MainWindow(
        appContext,
        config,
        configService,
        historyService,
        new CommandSearchService(),
        snippetService,
        new ElevationService(),
        new CommandRunner(),
        history,
        snippets,
        startupMessages);

    app.Run(mainWindow);
}
