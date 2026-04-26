# PowerShell TUI Dashboard

PowerShell TUI Dashboard is a Terminal.Gui-based terminal workspace for running PowerShell commands from a text UI. The V2 app keeps persistent `pwsh` sessions alive, supports multiple independent sessions, and adds command history search, snippets, app commands, and safer output handling.

## Requirements

- .NET SDK 8 or newer
- PowerShell 7 available as `pwsh`
- Windows, macOS, or Linux for normal use
- Windows for the optional elevated relaunch command

The current project targets `net10.0`, so use the SDK installed for this repo when building locally.

## Build

From the solution root:

```powershell
dotnet build
```

Run the automated service tests:

```powershell
dotnet test
```

Or from the project directory:

```powershell
cd PsTuiDashboard
dotnet build
```

## Run

From the solution root:

```powershell
dotnet run --project .\PsTuiDashboard\PsTuiDashboard.csproj
```

From the project directory:

```powershell
dotnet run
```

## Files

Runtime files are stored in the `PsTuiDashboard` project directory:

- `appsettings.json` - app configuration
- `history.json` - command history
- `snippets.json` - command snippets and favourites
- `logs\` - saved output logs by default

## Configuration

`appsettings.json` is created if missing and recovered with defaults if invalid.

```json
{
  "StartDirectory": "C:\\source",
  "MaxHistoryItems": 500,
  "MaxOutputLinesPerSession": 5000,
  "ShellPath": "pwsh",
  "UseNoProfile": true,
  "UsePersistentShell": true,
  "ShowTimestamps": false,
  "SaveFailedCommandsToHistory": true,
  "DefaultLogDirectory": "logs"
}
```

Set `UsePersistentShell` to `false` to use one-shot command execution as a fallback.

## App Commands

Commands beginning with `:` are handled by the dashboard and are not sent to PowerShell.

```text
:help           Show help
:clear          Clear current session output
:history        Open history search
:clear-history  Clear command history and history.json
:snippets       Open snippets picker
:config         Show current config
:reload-config  Reload config and snippets
:restart-shell  Restart current persistent shell
:elevate        Relaunch as administrator on Windows
:exit           Exit app
```

## Shortcuts

```text
Enter           Run command
Ctrl+R          Search history
Ctrl+S          Open snippets
Ctrl+L          Clear output
Ctrl+O          Save current output to a log file
Ctrl+T          New session
Ctrl+W          Close current session
Ctrl+Tab        Next session
Ctrl+P          Previous session fallback
Ctrl+C          Cancel running command
Esc             Clear command input
F10             Exit
```

`Ctrl+Shift+Tab` is noted as a TODO in the app because Terminal.Gui and terminal hosts handle it inconsistently. `Ctrl+P` is the reliable previous-session shortcut.

## Sessions

Each session has its own:

- persistent PowerShell process
- working directory
- output buffer
- command input state

Commands such as `cd`, variables, environment changes, and functions persist within a session when `UsePersistentShell` is enabled.

## Snippets

`snippets.json` contains reusable commands. Selecting a snippet inserts its command into the input field; it does not run automatically.

```json
[
  {
    "Name": "Git Update Main",
    "Command": "git fetch upstream; git checkout main; git merge upstream/main; git push origin main",
    "Description": "Updates local and origin main from upstream.",
    "Category": "Git"
  }
]
```

## Validation

Useful checks:

```powershell
dotnet build
dotnet run --project .\PsTuiDashboard\PsTuiDashboard.csproj
```

Inside the app, try:

```powershell
pwd
cd ..
$testVar = "hello"
$testVar
git --version
dotnet --version
:help
:clear
:snippets
:history
:clear-history
:restart-shell
```

Confirm that variables and `cd` persist in one session, separate sessions keep independent state, history and snippets load, and large output is trimmed instead of growing without limit.

<img width="1198" height="718" alt="TUI commands" src="https://github.com/user-attachments/assets/8219f076-8613-4e80-b0f1-1ff83409bd49" />

<img width="1192" height="711" alt="history search" src="https://github.com/user-attachments/assets/9ce6d517-bc95-4a74-b728-3b6ee9dc0ec2" />

