# NPCCommands.OpenMod: NPC Setup Guide

[Back to the README](https://github.com/NasivaTR/NPCCommands.OpenMod#readme)

## Unturned NPC Setup Guide

### How Unturned NPCs Trigger `NPCCommands.OpenMod`

1. A player interacts with an **NPC Character** (`Type NPC`) or **Interactive Object** (`Interactability Dialogue`), opening a **Dialogue** (`Type Dialogue`).
2. Clicking a dialogue response or finishing a quest modifies a player flag via **`Flag_Short`**, **`Flag_Bool`**, **`Flag_Math`**, or **Quest Completion**.
3. OpenMod emits `UnturnedPlayerFlagChangedEvent`, and **NPCCommands.OpenMod** immediately matches the flag ID/value and dispatches your configured commands.

### Important Unturned `.dat` Rules

- **Folder Layout:** Place custom NPC files in your map or server bundle under `Bundles/NPCs/Characters/<Name>/`, `Bundles/NPCs/Dialogues/<Name>/`, and `Bundles/NPCs/Quests/<Name>/`. Each folder contains two files: `Asset.dat` (logic) and `English.dat` (visible text).
- **ID & GUID Requirements:** All custom `ID` values must be **`>= 2000`** (IDs below `2000` are reserved for vanilla assets). Give each asset a unique 32-character hex `GUID`.
- **`Flag_Bool` Mapping:** In Unturned, `Reward_#_Type Flag_Bool` with `Value True` sets flag value **`1`**, and `Value False` sets **`0`**.
- **Required `Modification` Key:** When using `Reward_#_Type Flag_Short`, you **must** include `Reward_#_Modification Assign` (or `Increment` / `Decrement`); omitting it does nothing.
- **Avoid Flag Collisions:** Completing an Unturned `Quest` (`ID 2100`) automatically sets flag `2100` to `1`. Keep custom `questFlagId` numbers (e.g., `5100+`) separate from your `Quest` IDs unless intentionally triggering on quest turn-in.

---

### Example 1 — One-Time Starter Kit NPC (Console Rewards + Native Lock)

Give new players items and XP once per character using `Flag_Bool` to lock the button after claiming.

**NPC Character — `Bundles/NPCs/Characters/Supply_Officer/Asset.dat`**
```text
GUID a1b2c3d4e5f64789a1b2c3d4e5f60001
Type NPC
ID 2000
Dialogue 2001
Pose STAND
Shirt 234
Pants 235
Hat 239
```

**NPC Localization — `Bundles/NPCs/Characters/Supply_Officer/English.dat`**
```text
Name Supply Officer
Character <color=rare>Supply Officer</color>
```

**NPC Dialogue — `Bundles/NPCs/Dialogues/Supply_Dialogue/Asset.dat`**
```text
GUID a1b2c3d4e5f64789a1b2c3d4e5f60002
Type Dialogue
ID 2001

Messages 2

// Message 0: Shown only before flag 5100 is claimed
Message_0_Pages 1
Message_0_Responses 1
Message_0_Response_0 0
Message_0_Conditions 1
Message_0_Condition_0_Type Flag_Bool
Message_0_Condition_0_ID 5100
Message_0_Condition_0_Value False
Message_0_Condition_0_Allow_Unset

// Message 1: Shown to players who already claimed the starter pack
Message_1_Pages 1
Message_1_Responses 1
Message_1_Response_0 1

Responses 2

// Response 0: Sets Flag 5100 = 1 -> triggers NPCCommands, then locks Message 0
Response_0_Rewards 1
Response_0_Reward_0_Type Flag_Bool
Response_0_Reward_0_ID 5100
Response_0_Reward_0_Value True

// Response 1: Goodbye
Response_1_Dialogue 0
```

**Dialogue Localization — `Bundles/NPCs/Dialogues/Supply_Dialogue/English.dat`**
```text
Message_0_Page_0 Welcome to the safezone! Need starter gear?
Message_1_Page_0 You already received your starter supplies. Stay safe out there!
Response_0 Claim starter supplies
Response_1 Goodbye
```

**Matching `config.yaml` Binding:**
```yaml
questBindings:
  - questFlagId: 5100
    targetValue: 1
    matchAnyValue: false
    runAsConsole: true
    cooldownSeconds: 5
    resetFlagAfterTrigger: false
    requiredPermission: ""
    commandLines:
      - "give {steamid} 16"
      - "experience {steamid} 500"
      - "say {name} claimed their starter supplies!"
```

---

### Example 2 — Running a Command as the Player (`runAsConsole: false`)

Let an NPC act as an interactive menu button for existing player commands (such as `/wallet`, `/kit`, or `/home`), while respecting the player's own OpenMod role permissions.

**Dialogue Response (`Bundles/NPCs/Dialogues/Menu_Dialogue/Asset.dat`):**
```text
GUID b2c3d4e5f64789a1b2c3d4e5f60003
Type Dialogue
ID 2002

Messages 1
Message_0_Pages 1
Message_0_Responses 1
Message_0_Response_0 0

Responses 1
Response_0_Rewards 1
Response_0_Reward_0_Type Flag_Short
Response_0_Reward_0_ID 5105
Response_0_Reward_0_Value 2
Response_0_Reward_0_Modification Assign
```

**`English.dat`:**
```text
Message_0_Page_0 Want to check your account balance?
Response_0 Check my wallet
```

**Matching `config.yaml` Binding:**
```yaml
  - questFlagId: 5105
    targetValue: 2
    matchAnyValue: false
    runAsConsole: false
    cooldownSeconds: 2
    resetFlagAfterTrigger: true
    requiredPermission: ""
    commandLines:
      - "wallet"
```

---

### Example 3 — Repeatable VIP Service NPC (`requiredPermission` + `cooldownSeconds` + `resetFlagAfterTrigger`)

Create a repeatable Medic/Repair NPC restricted to VIPs (`vip.medic`). Even though `runAsConsole` is `true`, `requiredPermission` checks `NPCCommands.OpenMod:vip.medic` on the player before executing, `cooldownSeconds` blocks 20 Hz click-spam, and `resetFlagAfterTrigger` removes the flag cleanly.

**Dialogue Response (`Asset.dat` snippet):**
```text
Response_0_Rewards 1
Response_0_Reward_0_Type Flag_Short
Response_0_Reward_0_ID 5120
Response_0_Reward_0_Value 1
Response_0_Reward_0_Modification Assign
```

**Matching `config.yaml` Binding:**
```yaml
  - questFlagId: 5120
    targetValue: 1
    matchAnyValue: false
    runAsConsole: true
    cooldownSeconds: 60
    resetFlagAfterTrigger: true
    requiredPermission: "vip.medic"
    commandLines:
      - "heal {steamid}"
```

*(Grant `NPCCommands.OpenMod:vip.medic` to your VIP role in `openmod.roles.yaml`.)*

---

### Example 4 — Multi-Option NPC Dialogue (Single Flag ID, Multiple Values)

Use one `questFlagId` (`5110`) with different `targetValue` bindings for each dialogue choice (e.g., choosing a travel destination).

**Dialogue `Asset.dat`:**
```text
GUID c3d4e5f64789a1b2c3d4e5f60004
Type Dialogue
ID 2003

Messages 1
Message_0_Pages 1
Message_0_Responses 2
Message_0_Response_0 0
Message_0_Response_1 1

Responses 2
Response_0_Rewards 1
Response_0_Reward_0_Type Flag_Short
Response_0_Reward_0_ID 5110
Response_0_Reward_0_Value 1
Response_0_Reward_0_Modification Assign

Response_1_Rewards 1
Response_1_Reward_0_Type Flag_Short
Response_1_Reward_0_ID 5110
Response_1_Reward_0_Value 2
Response_1_Reward_0_Modification Assign
```

**Matching `config.yaml` Bindings:**
```yaml
  - questFlagId: 5110
    targetValue: 1
    runAsConsole: true
    cooldownSeconds: 10
    resetFlagAfterTrigger: true
    commandLines:
      - "teleport {steamid} Seattle"
  - questFlagId: 5110
    targetValue: 2
    runAsConsole: true
    cooldownSeconds: 10
    resetFlagAfterTrigger: true
    commandLines:
      - "teleport {steamid} Everett"
```

---

### Example 5 — Quest Completion & Wildcard Progress Counter (`matchAnyValue`)

When an Unturned quest (`Quest` ID `2100`) completes, Unturned automatically sets flag `2100` to `1` — no extra `Flag_Short` reward needed. Meanwhile, `matchAnyValue: true` reacts to every increment of a counter flag (`5130`) using `{value}`.

```yaml
  - questFlagId: 2100
    targetValue: 1
    runAsConsole: true
    commandLines:
      - "sendmoney {steamid} 250"
      - "say {name} completed the Ranger Bounty quest!"
  - questFlagId: 5130
    targetValue: 0
    matchAnyValue: true
    runAsConsole: true
    cooldownSeconds: 1
    commandLines:
      - "say {name} reached milestone step {value}!"
```

---

## Troubleshooting

- **Commands did not run when clicking an NPC option:** Set `traceExecution: true` in `config.yaml` to see matched flags, permission checks, and active cooldowns in the console without enabling `debugMode`.
- **Test without waiting for NPCs or enabling `Cheats`:** Vanilla `/flag` requires `Cheats` enabled and slash syntax (`/flag <player>/<id>/<value>`). Use `/npcc test <player> <flagId> <value>` or `/npcc setflag <player> <flagId> <value>` directly.
- **Asset errors on server boot:** Check `U3DS/Logs/Server_*.log` for missing `ID >= 2000`, missing `English.dat` lines, or forgotten `Reward_#_Modification Assign` properties.

---

## AI Prompt for Generating NPCs

If you want an AI assistant to generate ready-to-use Unturned NPC files and matching `config.yaml` bindings for you, copy and customize the prompt below:

```text
Create a complete Unturned NPC setup compatible with the NPCCommands.OpenMod plugin.

What I want this NPC to do:
- NPC Role / Theme: [e.g., Safezone Kit Officer / VIP Medic / Quest Rewarder]
- Options / Buttons: [describe each dialogue button, condition, cooldown, permission, and server/player command]
- Starting Asset ID: [e.g., 2010] and Starting Flag ID: [e.g., 5200]

Strict Unturned .dat & NPCCommands.OpenMod rules to follow:
1. Generate separate code blocks for each file:
   - Bundles/NPCs/Characters/<Name>/Asset.dat and English.dat (Type NPC)
   - Bundles/NPCs/Dialogues/<Name>/Asset.dat and English.dat (Type Dialogue)
   - (If needed) Bundles/NPCs/Quests/<Name>/Asset.dat and English.dat (Type Quest)
   - Matching questBindings YAML entries for OpenMod config.yaml
2. Use ID >= 2000 for all custom assets and unique 32-char lowercase hex GUIDs.
3. Use space-separated Key Value format in both Asset.dat and English.dat (not '=').
4. Always include Reward_#_Modification Assign (or Increment/Decrement) when using Reward_#_Type Flag_Short. Remember Flag_Bool True maps to 1 and False maps to 0.
5. Avoid flag ID collisions with Quest IDs (completing Quest ID N automatically sets flag N = 1).
6. In NPCCommands.OpenMod commandLines:
   - Strip leading '/'.
   - Always use {steamid} for player-targeted commands (give {steamid} ..., heal {steamid}, teleport {steamid} ...) and reserve {name} only for chat/say messages.
   - Available placeholders: {steamid}, {name}, {flag}, {value}.
   - Output exact YAML fields under questBindings: questFlagId, targetValue, matchAnyValue, runAsConsole, cooldownSeconds, resetFlagAfterTrigger, requiredPermission, commandLines.
   - For repeatable NPC actions, set cooldownSeconds (> 0) and resetFlagAfterTrigger: true so click-spam is prevented without requiring Cheats.
   - Note that requiredPermission: "example" registers NPCCommands.OpenMod:example automatically for openmod.roles.yaml.
```
