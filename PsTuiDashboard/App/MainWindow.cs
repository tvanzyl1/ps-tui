using System.Collections.ObjectModel;
using System.Text.Json;
using PsTuiDashboard.Models;
using Terminal.Gui.App;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace PsTuiDashboard.App;

public sealed class MainWindow : Window
{
    private readonly AppRuntimeContext _context;
    private readonly AppConfig _config;
    private readonly ConfigService _configService;
    private readonly CommandHistoryService _historyService;
    private readonly CommandSearchService _searchService;
    private readonly SnippetService _snippetService;
    private readonly ElevationService _elevationService;
    private readonly CommandRunner _commandRunner;
    private readonly ObservableCollection<string> _historyItems = [];
    private readonly List<CommandHistoryItem> _historyRecords = [];
    private readonly List<CommandSnippet> _snippets;
    private readonly List<SessionTabView> _sessions = [];
    private readonly Label _tabsLabel;
    private readonly Label _outputView;
    private readonly TextField _inputField;
    private readonly Label _promptLabel;
    private readonly Label _statusLabel;
    private readonly ListView _historyListView;
    private int _currentSessionIndex = -1;
    private int _sessionCounter;

    public MainWindow(
        AppRuntimeContext context,
        AppConfig config,
        ConfigService configService,
        CommandHistoryService historyService,
        CommandSearchService searchService,
        SnippetService snippetService,
        ElevationService elevationService,
        CommandRunner commandRunner,
        IReadOnlyList<CommandHistoryItem> history,
        IReadOnlyList<CommandSnippet> snippets,
        IReadOnlyList<string> startupMessages)
    {
        _context = context;
        _config = config;
        _configService = configService;
        _historyService = historyService;
        _searchService = searchService;
        _snippetService = snippetService;
        _elevationService = elevationService;
        _commandRunner = commandRunner;
        _snippets = snippets.ToList();

        Title = "PowerShell TUI Dashboard V2";
        Width = Dim.Fill();
        Height = Dim.Fill();

        _tabsLabel = new Label
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1
        };

        var historyPane = new FrameView
        {
            Title = "History",
            X = 0,
            Y = 1,
            Width = Dim.Percent(30),
            Height = Dim.Fill(3)
        };

        var outputPane = new FrameView
        {
            Title = "Output",
            X = Pos.Right(historyPane),
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Percent(75)
        };

        var inputPane = new FrameView
        {
            Title = "Command",
            X = Pos.Left(outputPane),
            Y = Pos.Bottom(outputPane),
            Width = Dim.Fill(),
            Height = Dim.Fill(2)
        };

        _statusLabel = new Label
        {
            X = 0,
            Y = Pos.Bottom(inputPane),
            Width = Dim.Fill(),
            Height = 1
        };

        _historyListView = new ListView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        _historyListView.SetSource(_historyItems);
        _historyListView.Accepting += (_, e) =>
        {
            e.Handled = true;
            PopulateInputFromHistory();
        };

        _outputView = new Label
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(),
            TextAlignment = Alignment.Start
        };
        _outputView.SetScheme(new Scheme(new Terminal.Gui.Drawing.Attribute(Color.White, Color.Black)));

        _promptLabel = new Label
        {
            X = 0,
            Y = 0,
            Text = "PS>"
        };

        _inputField = new TextField
        {
            X = Pos.Right(_promptLabel) + 1,
            Y = 0,
            Width = Dim.Fill()
        };
        _inputField.Accepting += async (_, e) =>
        {
            e.Handled = true;
            await ExecuteCurrentInputAsync().ConfigureAwait(false);
        };
        _inputField.KeyDown += (_, key) =>
        {
            if (TryHandleInputNavigation(key))
            {
                key.Handled = true;
            }
        };

        historyPane.Add(_historyListView);
        outputPane.Add(_outputView);
        inputPane.Add(_promptLabel, _inputField);
        Add(_tabsLabel, historyPane, outputPane, inputPane, _statusLabel);

        KeyDown += (_, key) =>
        {
            if (TryHandleGlobalKey(key))
            {
                key.Handled = true;
            }
        };

        LoadHistory(history);
        AddSession("default", ResolveStartDirectory());

        foreach (var message in startupMessages)
        {
            AppendOutput(message);
        }

        AppendOutput(BuildHelpText());
        _inputField.SetFocus();
    }

    private bool TryHandleGlobalKey(Key key)
    {
        if (key == Key.F10)
        {
            RequestStop();
            return true;
        }

        if (key == Key.T.WithCtrl)
        {
            AddSession($"session{++_sessionCounter}", CurrentSession.State.WorkingDirectory);
            return true;
        }

        if (key == Key.W.WithCtrl)
        {
            CloseCurrentSession();
            return true;
        }

        if (key == Key.Tab.WithCtrl)
        {
            SwitchSession(1);
            return true;
        }

        // TODO: Terminal.Gui v2 key handling differs by terminal for Ctrl+Shift+Tab.
        // Ctrl+P is provided as a reliable previous-tab alternative.
        if (key == Key.P.WithCtrl)
        {
            SwitchSession(-1);
            return true;
        }

        if (key == Key.R.WithCtrl)
        {
            ShowHistorySearch();
            return true;
        }

        if (key == Key.S.WithCtrl)
        {
            ShowSnippetsPicker();
            return true;
        }

        if (key == Key.O.WithCtrl)
        {
            SaveCurrentOutput();
            return true;
        }

        if (key == Key.L.WithCtrl)
        {
            ClearOutput();
            return true;
        }

        if (key == Key.Esc)
        {
            _inputField.Text = string.Empty;
            CurrentSession.State.CurrentInput = "";
            return true;
        }

        if (key == Key.C.WithCtrl && CurrentSession.CurrentExecutionCts is not null)
        {
            CurrentSession.CurrentExecutionCts.Cancel();
            AppendOutput("Command cancellation requested.");
            return true;
        }

        return false;
    }

    private bool TryHandleInputNavigation(Key key)
    {
        if (key == Key.CursorUp)
        {
            NavigateInputHistory(-1);
            return true;
        }

        if (key == Key.CursorDown)
        {
            NavigateInputHistory(1);
            return true;
        }

        return false;
    }

    private async Task ExecuteCurrentInputAsync()
    {
        var session = CurrentSession;
        if (session.IsRunningCommand)
        {
            AppendOutput("A command is already running in this session.");
            return;
        }

        var command = _inputField.Text?.ToString()?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        _inputField.Text = "";
        session.State.CurrentInput = "";
        session.InputHistoryIndex = session.InputHistory.Count;

        if (await TryHandleAppCommandAsync(command).ConfigureAwait(false))
        {
            return;
        }

        AppendOutput($"{BuildPrompt(session)} {command}");
        session.CurrentExecutionCts = new CancellationTokenSource();
        _inputField.ReadOnly = true;

        CommandResult result;
        try
        {
            result = _config.UsePersistentShell
                ? await session.Shell.RunAsync(command, session.CurrentExecutionCts.Token).ConfigureAwait(false)
                : await _commandRunner.RunAsync(
                    command,
                    session.State.WorkingDirectory,
                    _config,
                    line => InvokeOnUiThread(() => AppendOutput(session, line)),
                    line => InvokeOnUiThread(() => AppendOutput(session, line)),
                    session.CurrentExecutionCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = CreateResult(command, -2);
            InvokeOnUiThread(() => AppendOutput(session, "Command canceled."));
        }
        catch (Exception ex)
        {
            result = CreateResult(command, -1);
            InvokeOnUiThread(() => AppendOutput(session, $"Command failed: {ex.Message}"));
        }
        finally
        {
            InvokeOnUiThread(() =>
            {
                session.CurrentExecutionCts?.Dispose();
                session.CurrentExecutionCts = null;
                _inputField.ReadOnly = false;
                _inputField.SetFocus();
            });
        }

        InvokeOnUiThread(() =>
        {
            if (_config.UsePersistentShell)
            {
                session.State.WorkingDirectory = session.Shell.WorkingDirectory;
                RefreshPrompt();
            }

            AppendOutput(session, $"Exit code: {result.ExitCode}");
            SaveHistory(command, result.ExitCode, session.State.WorkingDirectory);
        });
    }

    private async Task<bool> TryHandleAppCommandAsync(string command)
    {
        var parts = command.Split(' ', 2, StringSplitOptions.TrimEntries);
        var verb = parts[0].ToLowerInvariant();
        var arg = parts.Length > 1 ? parts[1] : "";

        if (!verb.StartsWith(":", StringComparison.Ordinal))
        {
            if (!_config.UsePersistentShell && string.Equals(verb, "cd", StringComparison.OrdinalIgnoreCase))
            {
                ChangeOneShotDirectory(arg);
                SaveHistory(command, 0, CurrentSession.State.WorkingDirectory);
                return true;
            }

            return false;
        }

        switch (verb)
        {
            case ":help":
                AppendOutput(BuildHelpText());
                return true;
            case ":clear":
                ClearOutput();
                return true;
            case ":config":
                AppendOutput(JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true }));
                return true;
            case ":reload-config":
                ReloadConfig();
                return true;
            case ":history":
                ShowHistorySearch();
                return true;
            case ":clear-history":
                ClearHistory();
                return true;
            case ":snippets":
                ShowSnippetsPicker();
                return true;
            case ":restart-shell":
                RestartCurrentShell();
                return true;
            case ":elevate":
                AppendOutput(_elevationService.RelaunchElevated());
                return true;
            case ":exit":
                await Task.Yield();
                RequestStop();
                return true;
            default:
                AppendOutput($"Unknown app command: {verb}. Try :help.");
                return true;
        }
    }

    private void AddSession(string name, string workingDirectory)
    {
        var session = new SessionTabView(
            name,
            workingDirectory,
            _config,
            _configService,
            (owner, line) => InvokeOnUiThread(() => AppendOutput(owner, line)));

        foreach (var item in _historyRecords)
        {
            session.InputHistory.Add(item.Command);
        }

        session.InputHistoryIndex = session.InputHistory.Count;
        _sessions.Add(session);
        _currentSessionIndex = _sessions.Count - 1;

        if (_config.UsePersistentShell)
        {
            _ = session.Shell.StartAsync();
        }

        RefreshTabs();
        RefreshPrompt();
        RefreshOutput();
    }

    private void CloseCurrentSession()
    {
        if (_sessions.Count <= 1)
        {
            AppendOutput("At least one session must remain open.");
            return;
        }

        var closing = CurrentSession;
        closing.Dispose();
        _sessions.RemoveAt(_currentSessionIndex);
        _currentSessionIndex = Math.Clamp(_currentSessionIndex, 0, _sessions.Count - 1);
        RefreshTabs();
        RefreshPrompt();
        RefreshOutput();
    }

    private void SwitchSession(int offset)
    {
        if (_sessions.Count == 0)
        {
            return;
        }

        CurrentSession.State.CurrentInput = _inputField.Text?.ToString() ?? "";
        _currentSessionIndex = (_currentSessionIndex + offset + _sessions.Count) % _sessions.Count;
        _inputField.Text = CurrentSession.State.CurrentInput;
        RefreshTabs();
        RefreshPrompt();
        RefreshOutput();
        _inputField.SetFocus();
    }

    private void RestartCurrentShell()
    {
        var session = CurrentSession;
        if (!_config.UsePersistentShell)
        {
            AppendOutput("Persistent shell mode is disabled; one-shot mode has no shell to restart.");
            return;
        }

        session.Shell.Restart(session.State.WorkingDirectory);
        AppendOutput("Restarted persistent shell session.");
    }

    private void ShowHistorySearch()
    {
        ShowPicker(
            "History Search",
            _historyRecords,
            item => $"{item.ExecutedAt:g} | {item.ExitCode,3} | {item.WorkingDirectory} | {item.Command}",
            item => _inputField.Text = item.Command,
            query => _searchService.Search(_historyRecords, query));
    }

    private void ShowSnippetsPicker()
    {
        ShowPicker(
            "Snippets",
            _snippets,
            item => $"{item.Category} | {item.Name} | {item.Command} | {item.Description}",
            item => _inputField.Text = item.Command,
            query => string.IsNullOrWhiteSpace(query)
                ? _snippets
                : _snippets.Where(item =>
                    item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Command.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Category.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList());
    }

    private void ShowPicker<T>(
        string title,
        IReadOnlyList<T> source,
        Func<T, string> format,
        Action<T> accept,
        Func<string, IReadOnlyList<T>> filter)
    {
        var items = new ObservableCollection<string>();
        var current = new List<T>();

        var overlay = new FrameView
        {
            Title = title,
            X = Pos.Center(),
            Y = Pos.Center(),
            Width = Dim.Percent(80),
            Height = Dim.Percent(70)
        };

        var query = new TextField
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill()
        };

        var listView = new ListView
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        listView.SetSource(items);

        void Refill(IReadOnlyList<T> values)
        {
            current.Clear();
            items.Clear();
            foreach (var value in values)
            {
                current.Add(value);
                items.Add(format(value));
            }
        }

        void Close()
        {
            Remove(overlay);
            SetNeedsDraw();
            _inputField.SetFocus();
        }

        query.TextChanged += (_, _) => Refill(filter(query.Text?.ToString() ?? ""));
        query.Accepting += (_, e) =>
        {
            e.Handled = true;
            if (current.Count > 0)
            {
                accept(current[Math.Clamp(listView.SelectedItem ?? 0, 0, current.Count - 1)]);
            }

            Close();
        };
        query.KeyDown += (_, key) =>
        {
            if (key == Key.Esc)
            {
                key.Handled = true;
                Close();
            }
        };
        listView.Accepting += (_, e) =>
        {
            e.Handled = true;
            var index = listView.SelectedItem ?? -1;
            if (index >= 0 && index < current.Count)
            {
                accept(current[index]);
            }

            Close();
        };
        listView.KeyDown += (_, key) =>
        {
            if (key == Key.Esc)
            {
                key.Handled = true;
                Close();
            }
        };

        overlay.Add(query, listView);
        Add(overlay);
        Refill(source);
        query.SetFocus();
    }

    private void LoadHistory(IReadOnlyList<CommandHistoryItem> history)
    {
        foreach (var item in history.TakeLast(_configService.GetSafeHistoryLimit(_config)))
        {
            _historyRecords.Add(item);
            _historyItems.Add(FormatHistoryEntry(item));
        }

        if (_historyItems.Count > 0)
        {
            _historyListView.SelectedItem = _historyItems.Count - 1;
        }
    }

    private void SaveHistory(string command, int exitCode, string workingDirectory)
    {
        if (string.IsNullOrWhiteSpace(command) || (exitCode != 0 && !_config.SaveFailedCommandsToHistory))
        {
            return;
        }

        if (_historyRecords.Count > 0 && string.Equals(_historyRecords[^1].Command, command, StringComparison.Ordinal))
        {
            return;
        }

        var item = new CommandHistoryItem
        {
            Command = command,
            ExecutedAt = DateTimeOffset.Now,
            WorkingDirectory = workingDirectory,
            ExitCode = exitCode
        };

        _historyRecords.Add(item);
        while (_historyRecords.Count > _configService.GetSafeHistoryLimit(_config))
        {
            _historyRecords.RemoveAt(0);
        }

        _historyItems.Clear();
        foreach (var historyItem in _historyRecords)
        {
            _historyItems.Add(FormatHistoryEntry(historyItem));
        }

        foreach (var session in _sessions)
        {
            session.InputHistory.Add(command);
            session.InputHistoryIndex = session.InputHistory.Count;
        }

        _historyService.Save(_historyRecords, _config);
        _historyListView.SelectedItem = _historyItems.Count - 1;
    }

    private void ClearHistory()
    {
        _historyRecords.Clear();
        _historyItems.Clear();

        foreach (var session in _sessions)
        {
            session.InputHistory.Clear();
            session.InputHistoryIndex = 0;
        }

        _historyService.Save(_historyRecords, _config);
        AppendOutput("Command history cleared.");
    }

    private string FormatHistoryEntry(CommandHistoryItem item) =>
        _config.ShowTimestamps ? $"{item.ExecutedAt:HH:mm:ss} {item.Command}" : item.Command;

    private void PopulateInputFromHistory()
    {
        var selectedIndex = _historyListView.SelectedItem;
        if (selectedIndex is null || selectedIndex < 0 || selectedIndex >= _historyRecords.Count)
        {
            return;
        }

        _inputField.Text = _historyRecords[selectedIndex.Value].Command;
        _inputField.SetFocus();
    }

    private void NavigateInputHistory(int offset)
    {
        var session = CurrentSession;
        if (session.InputHistory.Count == 0)
        {
            return;
        }

        session.InputHistoryIndex = Math.Clamp(session.InputHistoryIndex + offset, 0, session.InputHistory.Count);
        _inputField.Text = session.InputHistoryIndex == session.InputHistory.Count
            ? ""
            : session.InputHistory[session.InputHistoryIndex];
    }

    private void ChangeOneShotDirectory(string target)
    {
        var current = CurrentSession.State.WorkingDirectory;
        var resolved = string.IsNullOrWhiteSpace(target)
            ? ResolveStartDirectory()
            : Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(current, target));

        if (!Directory.Exists(resolved))
        {
            AppendOutput($"Directory not found: {resolved}");
            return;
        }

        CurrentSession.State.WorkingDirectory = resolved;
        AppendOutput($"Current directory: {resolved}");
        RefreshPrompt();
    }

    private void ClearOutput()
    {
        CurrentSession.ClearOutput();
        RefreshOutput();
    }

    private void SaveCurrentOutput()
    {
        try
        {
            var directory = Path.IsPathRooted(_config.DefaultLogDirectory)
                ? _config.DefaultLogDirectory
                : Path.Combine(_context.RootDirectory, _config.DefaultLogDirectory);
            Directory.CreateDirectory(directory);
            var fileName = $"{CurrentSession.State.Name}-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.log";
            var path = Path.Combine(directory, fileName);
            File.WriteAllText(path, CurrentSession.OutputText);
            AppendOutput($"Saved current output to {path}");
        }
        catch (Exception ex)
        {
            AppendOutput($"Unable to save output: {ex.Message}");
        }
    }

    private void ReloadConfig()
    {
        var (config, messages) = _configService.Load();
        CopyConfig(config, _config);
        foreach (var message in messages)
        {
            AppendOutput(message);
        }

        var (snippets, snippetMessages) = _snippetService.Load();
        _snippets.Clear();
        _snippets.AddRange(snippets);
        foreach (var message in snippetMessages)
        {
            AppendOutput(message);
        }

        AppendOutput("Config reloaded. Existing persistent shells keep their current process until restarted.");
        RefreshStatus();
    }

    private void AppendOutput(string line) => AppendOutput(CurrentSession, line);

    private void AppendOutput(SessionTabView session, string line)
    {
        if (_config.ShowTimestamps)
        {
            line = $"[{DateTimeOffset.Now:HH:mm:ss}] {line}";
        }

        session.AppendOutput(line);
        if (ReferenceEquals(session, CurrentSession))
        {
            RefreshOutput();
        }
    }

    private void RefreshOutput()
    {
        _outputView.Text = CurrentSession.OutputText;
        RefreshStatus();
    }

    private void RefreshPrompt()
    {
        _promptLabel.Text = BuildPrompt(CurrentSession);
        _inputField.X = Pos.Right(_promptLabel) + 1;
        RefreshStatus();
    }

    private void RefreshTabs()
    {
        var pieces = new List<string>();
        for (var index = 0; index < _sessions.Count; index++)
        {
            var name = _sessions[index].State.Name;
            pieces.Add(index == _currentSessionIndex ? $"[{name}]" : $" {name} ");
        }

        pieces.Add(" + Ctrl+T ");
        _tabsLabel.Text = string.Join(" ", pieces);
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        var elevated = _elevationService.IsElevated() ? "Elevated" : "Standard";
        var mode = _config.UsePersistentShell ? "persistent" : "one-shot";
        _statusLabel.Text = $"{elevated} | {mode} | {CurrentSession.State.WorkingDirectory} | Ctrl+R history  Ctrl+S snippets  Ctrl+O save  Ctrl+P prev-tab";
    }

    private void InvokeOnUiThread(Action action)
    {
        if (App is { } app)
        {
            app.Invoke(action);
            return;
        }

        action();
    }

    private string ResolveStartDirectory() =>
        Directory.Exists(_config.StartDirectory) ? Path.GetFullPath(_config.StartDirectory) : Environment.CurrentDirectory;

    private string BuildPrompt(SessionTabView session) => $"PS {session.State.WorkingDirectory}>";

    private SessionTabView CurrentSession => _sessions[Math.Max(0, _currentSessionIndex)];

    private static CommandResult CreateResult(string command, int exitCode) => new()
    {
        Command = command,
        ExitCode = exitCode,
        StartedAt = DateTimeOffset.Now,
        FinishedAt = DateTimeOffset.Now
    };

    private static void CopyConfig(AppConfig source, AppConfig target)
    {
        target.StartDirectory = source.StartDirectory;
        target.MaxHistoryItems = source.MaxHistoryItems;
        target.MaxOutputLinesPerSession = source.MaxOutputLinesPerSession;
        target.ShellPath = source.ShellPath;
        target.UseNoProfile = source.UseNoProfile;
        target.UsePersistentShell = source.UsePersistentShell;
        target.ShowTimestamps = source.ShowTimestamps;
        target.SaveFailedCommandsToHistory = source.SaveFailedCommandsToHistory;
        target.DefaultLogDirectory = source.DefaultLogDirectory;
    }

    private static string BuildHelpText() =>
        """
        PowerShell TUI Dashboard Help

        Commands:
          :help           Show help
          :clear          Clear output
          :history        Open history search
          :clear-history  Clear command history
          :snippets       Open snippets
          :reload-config  Reload config
          :restart-shell  Restart current shell session
          :elevate        Relaunch as administrator
          :exit           Exit app

        Shortcuts:
          Enter           Run command
          Ctrl+R          Search history
          Ctrl+S          Snippets
          Ctrl+L          Clear output
          Ctrl+O          Save output
          Ctrl+T          New tab
          Ctrl+W          Close tab
          Ctrl+Tab        Next tab
          Ctrl+P          Previous tab
          F10             Exit
        """;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var session in _sessions)
            {
                session.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
