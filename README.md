# 🗣️ NPCCommands.OpenMod

**Run console or player commands when an NPC quest flag changes.**

![OpenMod](https://img.shields.io/badge/OpenMod-3.8%2B-7c3aed?style=for-the-badge) [![NuGet](https://img.shields.io/nuget/v/NPCCommands.OpenMod?style=for-the-badge&color=16a34a)](https://www.nuget.org/packages/NPCCommands.OpenMod) [![License](https://img.shields.io/badge/License-MIT-64748b?style=for-the-badge)](https://github.com/NasivaTR/NPCCommands.OpenMod/blob/main/LICENSE)

[**⬇️ Download**](https://github.com/NasivaTR/NPCCommands.OpenMod/releases/latest) · [RocketMod version](https://github.com/NasivaTR/NPCCommands) · [NPC setup guide](https://github.com/NasivaTR/NPCCommands.OpenMod/blob/main/NPC-GUIDE.md)

## ✨ Features

- Match an exact flag value, or any value of a flag.
- Per-player cooldowns, optional permission check and automatic flag reset.
- Run commands as the console or as the player, with placeholders.
- Test bindings in-game with `/npcc`, no cheats needed.

## ⚡ Setup

```text
openmod install NPCCommands.OpenMod
openmod reload
```

Settings are created in `OpenMod/plugins/NPCCommands.OpenMod/`. Manual install: put the DLL files from [Releases](https://github.com/NasivaTR/NPCCommands.OpenMod/releases/latest) into `OpenMod/plugins/`.

## 🎮 Commands

| Command | Permission | What it does |
| --- | --- | --- |
| `/npcc list` | `NPCCommands.OpenMod:commands.npcc` | Lists the loaded bindings. |
| `/npcc test <player> <flagId> [value]` | `NPCCommands.OpenMod:commands.npcc` | Simulates a flag change. |
| `/npcc setflag <player> <flagId> <value>` | `NPCCommands.OpenMod:commands.npcc` | Sets a quest flag. |
| `/npcc clearflag <player> <flagId>` | `NPCCommands.OpenMod:commands.npcc` | Removes a quest flag. |

Permission example:

```yaml
# Staff only
- NPCCommands.OpenMod:commands.npcc
```

## ⚙️ Configuration

`config.yaml`

```yaml
# Print startup and diagnostic logs
debugMode: false
# Log every match, skip and command
traceExecution: false
# One entry per flag action
questBindings:
  - questFlagId: 5100
    targetValue: 1
    matchAnyValue: false
    runAsConsole: true
    cooldownSeconds: 5
    resetFlagAfterTrigger: true
    requiredPermission: ""
    commandLines:
      - "say Trader arrival completed by {name}!"
      - "give {steamid} 16"
  - questFlagId: 5105
    targetValue: 2
    matchAnyValue: false
    runAsConsole: false
    cooldownSeconds: 0
    resetFlagAfterTrigger: false
    requiredPermission: ""
    commandLines:
      - "wallet"
```

## 💬 Translations

`translations.yaml`

```yaml
npcc:
  usage: "Usage: /npcc <list | test <player> <flagId> [value] | setflag <player> <flagId> <value> | clearflag <player> <flagId>>"
  player_not_found: "Online player '{Query}' was not found."
  invalid_flag: "Invalid flag ID '{FlagId}'. Must be between 0 and 65535."
  invalid_value: "Invalid flag value '{Value}'. Must be between -32768 and 32767."
  list_header: "Loaded quest bindings: {Count}"
  list_empty: "No quest bindings configured."
  list_item: "#{Order} Flag {FlagId}={Target} | {Mode} | cd:{Cooldown}s | reset:{Reset} | perm:{Permission} | cmds:{CmdCount}"
  test_none: "No bindings matched flag {FlagId}={FlagValue} for {Player}."
  test_done: "Simulated flag {FlagId}={FlagValue} for {Player} ({Count} binding(s) evaluated)."
  setflag_done: "Set flag {FlagId}={FlagValue} on {Player}."
  clearflag_done: "Cleared flag {FlagId} from {Player}."
```

## 📌 Good to Know

- Placeholders: `{steamid}`, `{name}`, `{flag}`, `{value}`. Use `{steamid}` for player targets, names may contain spaces.
- Nothing happens on click? Set `traceExecution` to `true` and watch the console.

## 🤝 Support & Contact

Discord: `nasiva` · [Report an issue](https://github.com/NasivaTR/NPCCommands.OpenMod/issues)

MIT licensed, provided "as is" without warranty.
