# AGENTS.md

Development happens only through Victor and Cursor agents.

## What this repo is

NetReadLine is a .NET 10 class library that reads a line with GNU Readline 8.3 style editing. Do not invent features or APIs beyond the approved public surface.

## Build, run, and test

```
dotnet build -c Debug
dotnet build -c Release
dotnet test -c Release
```

## Layout

| Path | What it is |
|---|---|
| `LICENSE` | MIT License. |
| `README.md` | Short description of the repository. |
| `AGENTS.md` | This file. |
| `.cursor/rules/coding-standards.mdc` | C# / .NET coding standards. |
| `NetReadLine.sln` | Solution. |
| `src/NetReadLine/` | Library project. Assembly and root namespace `NetReadLine`. |
| `tests/NetReadLine.Tests/` | xUnit tests. |
| `tests/NetReadLine.Tests.Host/` | Child-process host used by redirected-input and init-file tests. |
| `global.json` | Pins SDK `10.0.400` with `rollForward` `latestFeature`. |
| `Directory.Build.props` | Shared `net10.0` build settings. |

## Public surface

Namespace `NetReadLine`: `ReadLineEditor`, `ReadLineOptions`, `EditingMode`, `CompletionHandler`, `History`, `KeyStroke`, `ITerminal`. `ReadLine` is synchronous. There is no `ReadLineAsync`.

The library has no NuGet package dependencies and no native dependencies.

## Dependencies on other vdiamond repos

None yet. Update this section when code lands.

## Conventions

`.cursor/rules/coding-standards.mdc` is the governing standard. Two approved exceptions: `ReadLine` is synchronous, and the public names `AddToHistory` and `LoadInitFile` stay as specified.

## What not to touch

- Secrets and API keys. Do not commit them.
- The public API. Ask Victor before changing it.
- `.grok/` and other agent instruction formats. Agent instructions are this file and `.cursor/rules/`.
