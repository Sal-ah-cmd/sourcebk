# SourceBK

Builds software from its source code on your own PC and keeps it updated. In development; nothing here is finished yet.

- `src/SourceBK.Engine`: everything except windows. Knows no program by name.
- `src/SourceBK.Cli`: the engine from a terminal.
- `recipes`: how to build each program, as plain text.
- `tests`: run with `dotnet run --project tests/SourceBK.Tests`.
