# NetReadLine

.NET 10 library for Readline-style console line editing: Emacs and vi modes, history, completion, and `inputrc`.

The library targets `net10.0` and has no NuGet or native dependencies.

## Build and test

```
dotnet build -c Debug
dotnet build -c Release
dotnet test -c Release
```

## Public surface

Create a `ReadLineEditor`, optionally set `History`, `EditingMode`, `AddToHistory`, and `CompletionHandler`, then call `ReadLine(prompt)`. Bind keys with `BindKey` and `BindMacro`, and read settings with `SetVariable`, `GetVariable`, and `ReadInitFile`. All terminal I/O goes through `ITerminal`.

Guidance for Cursor agents is in [AGENTS.md](AGENTS.md).

## License

MIT. See [LICENSE](LICENSE).
