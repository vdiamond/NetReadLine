# AGENTS.md

Development happens only through Victor and Cursor agents.

## What this repo is

NetReadLine is a new repository. There is no code yet. Do not invent features or APIs.

## Build, run, and test

There is no code or tests yet. This is expected to be a .NET/C# project per `.cursor/rules/coding-standards.mdc`. Do not invent commands.

## Layout

| Path | What it is |
|---|---|
| `LICENSE` | MIT License. |
| `README.md` | Short description of the repository. |
| `AGENTS.md` | This file. |
| `.cursor/rules/coding-standards.mdc` | C# / .NET coding standards. |

## Dependencies on other vdiamond repos

None yet. Update this section when code lands.

## Conventions

`.cursor/rules/coding-standards.mdc` is the governing standard.

## What not to touch

- Secrets and API keys. Do not commit them.
- The public API. Ask Victor before changing it.
- `.grok/` and other agent instruction formats. Agent instructions are this file and `.cursor/rules/`.
