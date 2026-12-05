using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Localization;
using NPCCommands.OpenMod.Services;
using OpenMod.API.Commands;
using OpenMod.API.Users;
using OpenMod.Core.Commands;
using OpenMod.Core.Users;
using OpenMod.Unturned.Users;

namespace NPCCommands.OpenMod.Commands
{
    [Command("npcc")]
    [CommandDescription("Inspect, test, set, or clear NPC quest flag command bindings.")]
    [CommandSyntax("<list | test <player> <flagId> [value] | setflag <player> <flagId> <value> | clearflag <player> <flagId>>")]
    public class NpccCommand : global::OpenMod.Core.Commands.Command
    {
        private readonly IQuestDispatchService _dispatchService;
        private readonly IUnturnedUserDirectory _userDirectory;
        private readonly IStringLocalizer _localizer;

        public NpccCommand(
            IQuestDispatchService dispatchService,
            IUnturnedUserDirectory userDirectory,
            IStringLocalizer localizer,
            IServiceProvider serviceProvider) : base(serviceProvider)
        {
            _dispatchService = dispatchService;
            _userDirectory = userDirectory;
            _localizer = localizer;
        }

        protected override async Task OnExecuteAsync()
        {
            if (Context.Parameters.Length == 0)
            {
                await PrintAsync(_localizer["npcc:usage"]);
                return;
            }

            string action = Context.Parameters[0].ToLowerInvariant();
            switch (action)
            {
                case "list":
                    await HandleListAsync();
                    return;

                case "test":
                    await HandleTestAsync();
                    return;

                case "setflag":
                    await HandleSetFlagAsync();
                    return;

                case "clearflag":
                    await HandleClearFlagAsync();
                    return;

                default:
                    await PrintAsync(_localizer["npcc:usage"]);
                    return;
            }
        }

        private async Task HandleListAsync()
        {
            IReadOnlyList<IndexedBinding> bindings = _dispatchService.GetBindingsSnapshot();
            if (bindings.Count == 0)
            {
                await PrintAsync(_localizer["npcc:list_empty"]);
                return;
            }

            await PrintAsync(_localizer["npcc:list_header", new { Count = bindings.Count }]);
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i].Rule;
                string target = b.MatchAnyValue ? "*" : b.TargetValue.ToString();
                string mode = b.RunAsConsole ? "console" : "player";
                string perm = string.IsNullOrWhiteSpace(b.RequiredPermission) ? "none" : b.RequiredPermission.Trim();
                await PrintAsync(_localizer["npcc:list_item", new
                {
                    Order = i + 1,
                    FlagId = b.QuestFlagId,
                    Target = target,
                    Mode = mode,
                    Cooldown = b.CooldownSeconds,
                    Reset = b.ResetFlagAfterTrigger,
                    Permission = perm,
                    CmdCount = b.CommandLines?.Count ?? 0
                }]);
            }
        }

        private async Task HandleTestAsync()
        {
            if (Context.Parameters.Length < 3 || Context.Parameters.Length > 4)
            {
                await PrintAsync(_localizer["npcc:usage"]);
                return;
            }

            UnturnedUser? target = await ResolveUserAsync(Context.Parameters[1]);
            if (target == null)
            {
                return;
            }

            if (!ushort.TryParse(Context.Parameters[2], out ushort flagId))
            {
                await PrintAsync(_localizer["npcc:invalid_flag", new { FlagId = Context.Parameters[2] }]);
                return;
            }

            short flagValue = 1;
            if (Context.Parameters.Length == 4 && !short.TryParse(Context.Parameters[3], out flagValue))
            {
                await PrintAsync(_localizer["npcc:invalid_value", new { Value = Context.Parameters[3] }]);
                return;
            }

            int ran = await _dispatchService.DispatchFlagChangeAsync(target, flagId, flagValue);
            await PrintAsync(ran == 0
                ? _localizer["npcc:test_none", new { FlagId = flagId, FlagValue = flagValue, Player = target.DisplayName }]
                : _localizer["npcc:test_done", new { FlagId = flagId, FlagValue = flagValue, Player = target.DisplayName, Count = ran }]);
        }

        private async Task HandleSetFlagAsync()
        {
            if (Context.Parameters.Length != 4)
            {
                await PrintAsync(_localizer["npcc:usage"]);
                return;
            }

            UnturnedUser? target = await ResolveUserAsync(Context.Parameters[1]);
            if (target == null)
            {
                return;
            }

            if (!ushort.TryParse(Context.Parameters[2], out ushort flagId))
            {
                await PrintAsync(_localizer["npcc:invalid_flag", new { FlagId = Context.Parameters[2] }]);
                return;
            }

            if (!short.TryParse(Context.Parameters[3], out short flagValue))
            {
                await PrintAsync(_localizer["npcc:invalid_value", new { Value = Context.Parameters[3] }]);
                return;
            }

            await UniTask.SwitchToMainThread();
            target.Player.Player.quests.sendSetFlag(flagId, flagValue);
            await PrintAsync(_localizer["npcc:setflag_done", new { FlagId = flagId, FlagValue = flagValue, Player = target.DisplayName }]);
        }

        private async Task HandleClearFlagAsync()
        {
            if (Context.Parameters.Length != 3)
            {
                await PrintAsync(_localizer["npcc:usage"]);
                return;
            }

            UnturnedUser? target = await ResolveUserAsync(Context.Parameters[1]);
            if (target == null)
            {
                return;
            }

            if (!ushort.TryParse(Context.Parameters[2], out ushort flagId))
            {
                await PrintAsync(_localizer["npcc:invalid_flag", new { FlagId = Context.Parameters[2] }]);
                return;
            }

            await UniTask.SwitchToMainThread();
            target.Player.Player.quests.sendRemoveFlag(flagId);
            await PrintAsync(_localizer["npcc:clearflag_done", new { FlagId = flagId, Player = target.DisplayName }]);
        }

        private async Task<UnturnedUser?> ResolveUserAsync(string query)
        {
            UnturnedUser? target = _userDirectory.FindUser(query, UserSearchMode.FindByNameOrId);
            if (target == null)
            {
                await PrintAsync(_localizer["npcc:player_not_found", new { Query = query }]);
                return null;
            }

            return target;
        }
    }
}
