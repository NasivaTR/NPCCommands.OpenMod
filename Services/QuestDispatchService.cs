using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using NPCCommands.OpenMod.Models;
using OpenMod.API;
using OpenMod.API.Commands;
using OpenMod.API.Ioc;
using OpenMod.API.Permissions;
using OpenMod.API.Plugins;
using OpenMod.Core.Console;
using OpenMod.Core.Helpers;
using OpenMod.Unturned.Users;

namespace NPCCommands.OpenMod.Services
{
    public sealed class IndexedBinding
    {
        public int Index { get; }
        public QuestActionBinding Rule { get; }

        public IndexedBinding(int index, QuestActionBinding rule)
        {
            Index = index;
            Rule = rule;
        }
    }

    [Service]
    public interface IQuestDispatchService
    {
        IReadOnlyList<IndexedBinding> GetBindingsSnapshot();
        void ReloadBindings();
        void RemovePlayerCooldowns(ulong steamId);
        Task<int> DispatchFlagChangeAsync(UnturnedUser user, ushort flagId, short flagValue);
    }

    [PluginServiceImplementation(Lifetime = ServiceLifetime.Singleton)]
    public sealed class QuestDispatchService : IQuestDispatchService, IDisposable
    {
        private readonly IConfiguration _configuration;
        private readonly ICommandExecutor _commandExecutor;
        private readonly IPermissionChecker _permissionChecker;
        private readonly IPermissionRegistry _permissionRegistry;
        private readonly IPluginAccessor<NPCCommandsPlugin> _pluginAccessor;
        private readonly ILogger<QuestDispatchService> _logger;
        private readonly ConsoleActor _consoleActor;
        private readonly object _sync = new object();

        private List<IndexedBinding> _allBindings = new List<IndexedBinding>();
        private Dictionary<long, IndexedBinding[]> _exactIndex = new Dictionary<long, IndexedBinding[]>();
        private Dictionary<ushort, IndexedBinding[]> _wildcardIndex = new Dictionary<ushort, IndexedBinding[]>();
        private readonly Dictionary<(ulong SteamId, int BindingIndex), long> _cooldowns =
            new Dictionary<(ulong, int), long>();

        private IDisposable? _reloadToken;

        public QuestDispatchService(
            IConfiguration configuration,
            ICommandExecutor commandExecutor,
            IPermissionChecker permissionChecker,
            IPermissionRegistry permissionRegistry,
            IPluginAccessor<NPCCommandsPlugin> pluginAccessor,
            ILogger<QuestDispatchService> logger,
            ILogger<ConsoleActor> consoleLogger)
        {
            _configuration = configuration;
            _commandExecutor = commandExecutor;
            _permissionChecker = permissionChecker;
            _permissionRegistry = permissionRegistry;
            _pluginAccessor = pluginAccessor;
            _logger = logger;
            _consoleActor = new ConsoleActor(consoleLogger, "NPCCommandsConsole");
            ReloadBindings();
            _reloadToken = ChangeToken.OnChange(_configuration.GetReloadToken, ReloadBindings);
        }

        public IReadOnlyList<IndexedBinding> GetBindingsSnapshot()
        {
            lock (_sync)
            {
                return _allBindings.ToArray();
            }
        }

        public void ReloadBindings()
        {
            List<QuestActionBinding> entries =
                _configuration.GetSection("questBindings").Get<List<QuestActionBinding>>() ?? new List<QuestActionBinding>();

            var all = new List<IndexedBinding>();
            var exactBuckets = new Dictionary<long, List<IndexedBinding>>();
            var wildcardBuckets = new Dictionary<ushort, List<IndexedBinding>>();

            int order = 0;
            foreach (QuestActionBinding entry in entries)
            {
                if (entry.CommandLines == null || entry.CommandLines.Count == 0)
                {
                    continue;
                }

                var indexed = new IndexedBinding(order++, entry);
                all.Add(indexed);

                if (!string.IsNullOrWhiteSpace(entry.RequiredPermission))
                {
                    EnsurePermissionRegistered(entry.RequiredPermission.Trim());
                }

                if (entry.MatchAnyValue)
                {
                    if (!wildcardBuckets.TryGetValue(entry.QuestFlagId, out List<IndexedBinding> wList))
                    {
                        wList = new List<IndexedBinding>();
                        wildcardBuckets[entry.QuestFlagId] = wList;
                    }
                    wList.Add(indexed);
                }
                else
                {
                    long key = PackFlagKey(entry.QuestFlagId, entry.TargetValue);
                    if (!exactBuckets.TryGetValue(key, out List<IndexedBinding> eList))
                    {
                        eList = new List<IndexedBinding>();
                        exactBuckets[key] = eList;
                    }
                    eList.Add(indexed);
                }
            }

            var rebuiltExact = new Dictionary<long, IndexedBinding[]>(exactBuckets.Count);
            foreach (KeyValuePair<long, List<IndexedBinding>> pair in exactBuckets)
            {
                rebuiltExact[pair.Key] = pair.Value.ToArray();
            }

            var rebuiltWildcard = new Dictionary<ushort, IndexedBinding[]>(wildcardBuckets.Count);
            foreach (KeyValuePair<ushort, List<IndexedBinding>> pair in wildcardBuckets)
            {
                rebuiltWildcard[pair.Key] = pair.Value.ToArray();
            }

            lock (_sync)
            {
                _allBindings = all;
                _exactIndex = rebuiltExact;
                _wildcardIndex = rebuiltWildcard;
                _cooldowns.Clear();
            }
        }

        public void RemovePlayerCooldowns(ulong steamId)
        {
            lock (_sync)
            {
                if (_cooldowns.Count == 0)
                {
                    return;
                }

                List<(ulong, int)>? toRemove = null;
                foreach (KeyValuePair<(ulong SteamId, int BindingIndex), long> entry in _cooldowns)
                {
                    if (entry.Key.SteamId == steamId)
                    {
                        toRemove ??= new List<(ulong, int)>();
                        toRemove.Add(entry.Key);
                    }
                }

                if (toRemove == null)
                {
                    return;
                }

                for (int i = 0; i < toRemove.Count; i++)
                {
                    _cooldowns.Remove(toRemove[i]);
                }
            }
        }

        public async Task<int> DispatchFlagChangeAsync(UnturnedUser user, ushort flagId, short flagValue)
        {
            List<IndexedBinding>? matches = ResolveMatches(flagId, flagValue);
            if (matches == null || matches.Count == 0)
            {
                return 0;
            }

            ulong rawSteamId = user.SteamId.m_SteamID;
            string steamId = rawSteamId.ToString();
            string playerName = user.DisplayName;
            bool trace = _configuration.GetValue("traceExecution", false);
            int executedBindings = 0;

            for (int i = 0; i < matches.Count; i++)
            {
                IndexedBinding indexed = matches[i];
                QuestActionBinding binding = indexed.Rule;

                if (!string.IsNullOrWhiteSpace(binding.RequiredPermission) &&
                    !await HasRequiredPermissionAsync(user, binding.RequiredPermission.Trim()))
                {
                    if (trace)
                    {
                        _logger.LogInformation(
                            "Skipped [{FlagId}={FlagValue}] for {Player} ({SteamId}): missing permission '{Permission}'.",
                            flagId,
                            flagValue,
                            playerName,
                            steamId,
                            binding.RequiredPermission);
                    }
                    continue;
                }

                if (!TryConsumeCooldown(rawSteamId, indexed.Index, binding.CooldownSeconds))
                {
                    if (trace)
                    {
                        _logger.LogInformation(
                            "Skipped [{FlagId}={FlagValue}] for {Player} ({SteamId}): on cooldown ({Cooldown}s).",
                            flagId,
                            flagValue,
                            playerName,
                            steamId,
                            binding.CooldownSeconds);
                    }
                    continue;
                }

                executedBindings++;
                ICommandActor actor = binding.RunAsConsole ? (ICommandActor)_consoleActor : user;

                foreach (string rawCommand in binding.CommandLines)
                {
                    string command = FormatCommandLine(rawCommand, steamId, playerName, flagId, flagValue);
                    if (string.IsNullOrEmpty(command))
                    {
                        continue;
                    }

                    if (trace)
                    {
                        _logger.LogInformation(
                            "Dispatching [{FlagId}={FlagValue}] for {Player} ({SteamId}): {Command}",
                            flagId,
                            flagValue,
                            playerName,
                            steamId,
                            command);
                    }

                    string[] args = ArgumentsParser.ParseArguments(command);
                    if (args.Length > 0)
                    {
                        await _commandExecutor.ExecuteAsync(actor, args, string.Empty);
                    }
                }

                if (binding.ResetFlagAfterTrigger && user.Player?.Player?.quests != null)
                {
                    await UniTask.SwitchToMainThread();
                    user.Player.Player.quests.sendRemoveFlag(flagId);
                    if (trace)
                    {
                        _logger.LogInformation("Cleared flag {FlagId} for {Player} ({SteamId}).", flagId, playerName, steamId);
                    }
                }
            }

            return executedBindings;
        }

        private List<IndexedBinding>? ResolveMatches(ushort flagId, short flagValue)
        {
            long key = PackFlagKey(flagId, flagValue);
            lock (_sync)
            {
                _exactIndex.TryGetValue(key, out IndexedBinding[]? exact);
                _wildcardIndex.TryGetValue(flagId, out IndexedBinding[]? wildcard);

                if (exact == null && wildcard == null)
                {
                    return null;
                }

                int capacity = (exact?.Length ?? 0) + (wildcard?.Length ?? 0);
                var matches = new List<IndexedBinding>(capacity);
                if (exact != null)
                {
                    matches.AddRange(exact);
                }
                if (wildcard != null)
                {
                    matches.AddRange(wildcard);
                }
                return matches;
            }
        }

        private bool TryConsumeCooldown(ulong steamId, int bindingIndex, double cooldownSeconds)
        {
            if (cooldownSeconds <= 0)
            {
                return true;
            }

            long nowTicks = Stopwatch.GetTimestamp();
            var key = (steamId, bindingIndex);

            lock (_sync)
            {
                if (_cooldowns.TryGetValue(key, out long expiresAt) && nowTicks < expiresAt)
                {
                    return false;
                }

                long durationTicks = (long)(cooldownSeconds * Stopwatch.Frequency);
                _cooldowns[key] = nowTicks + durationTicks;
                return true;
            }
        }

        private string EnsurePermissionRegistered(string permission)
        {
            if (_permissionRegistry.FindPermission(permission) != null)
            {
                return permission;
            }

            IOpenModComponent? owner = _pluginAccessor.Instance;
            if (owner == null)
            {
                return permission;
            }

            string prefix = owner.OpenModComponentId + ":";
            string localPerm = permission.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? permission.Substring(prefix.Length)
                : permission;
            string qualified = prefix + localPerm;

            if (_permissionRegistry.FindPermission(qualified) == null)
            {
                _permissionRegistry.RegisterPermission(owner, localPerm);
            }

            return qualified;
        }

        private async Task<bool> HasRequiredPermissionAsync(UnturnedUser user, string permission)
        {
            string resolved = EnsurePermissionRegistered(permission);
            if (_permissionRegistry.FindPermission(resolved) == null)
            {
                return false;
            }

            return await _permissionChecker.CheckPermissionAsync(user, resolved) == PermissionGrantResult.Grant;
        }

        private static string FormatCommandLine(
            string template,
            string steamId,
            string playerName,
            ushort flagId,
            short flagValue)
        {
            if (string.IsNullOrWhiteSpace(template))
            {
                return string.Empty;
            }

            string normalized = template.Trim();
            if (normalized.IndexOf('{') < 0)
            {
                return normalized.TrimStart('/');
            }

            string flagText = flagId.ToString();
            string valueText = flagValue.ToString();

            var sb = new StringBuilder(normalized.Length + 24);
            int cursor = 0;
            while (cursor < normalized.Length)
            {
                int open = normalized.IndexOf('{', cursor);
                if (open < 0)
                {
                    sb.Append(normalized, cursor, normalized.Length - cursor);
                    break;
                }

                if (open > cursor)
                {
                    sb.Append(normalized, cursor, open - cursor);
                }

                int close = normalized.IndexOf('}', open + 1);
                if (close < 0)
                {
                    sb.Append(normalized, open, normalized.Length - open);
                    break;
                }

                string token = normalized.Substring(open, close - open + 1);
                string? replacement = ResolveToken(token, steamId, playerName, flagText, valueText);
                sb.Append(replacement ?? token);
                cursor = close + 1;
            }

            return sb.ToString().TrimStart('/');
        }

        private static string? ResolveToken(string token, string steamId, string playerName, string flagText, string valueText)
        {
            switch (token.ToLowerInvariant())
            {
                case "{steamid}":
                case "{uid}":
                case "{id}":
                    return steamId;
                case "{name}":
                case "{player}":
                case "{character}":
                    return playerName;
                case "{flag}":
                case "{npcflag}":
                    return flagText;
                case "{value}":
                case "{val}":
                    return valueText;
                default:
                    return null;
            }
        }

        private static long PackFlagKey(ushort flagId, short flagValue)
        {
            return ((long)flagId << 16) | (ushort)flagValue;
        }

        public void Dispose()
        {
            _reloadToken?.Dispose();
            _reloadToken = null;
        }
    }
}
