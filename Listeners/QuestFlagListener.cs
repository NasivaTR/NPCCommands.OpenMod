using System.Threading.Tasks;
using NPCCommands.OpenMod.Services;
using OpenMod.API.Eventing;
using OpenMod.Unturned.Players.Connections.Events;
using OpenMod.Unturned.Players.Quests.Events;
using OpenMod.Unturned.Users;

namespace NPCCommands.OpenMod.Listeners
{
    public sealed class QuestFlagListener :
        IEventListener<UnturnedPlayerFlagChangedEvent>,
        IEventListener<UnturnedPlayerDisconnectedEvent>
    {
        private readonly IUnturnedUserDirectory _userDirectory;
        private readonly IQuestDispatchService _dispatchService;

        public QuestFlagListener(
            IUnturnedUserDirectory userDirectory,
            IQuestDispatchService dispatchService)
        {
            _userDirectory = userDirectory;
            _dispatchService = dispatchService;
        }

        public Task HandleEventAsync(object? sender, UnturnedPlayerFlagChangedEvent @event)
        {
            UnturnedUser? user = _userDirectory.FindUser(@event.Player.SteamId);
            if (user == null)
            {
                return Task.CompletedTask;
            }

            return _dispatchService.DispatchFlagChangeAsync(user, @event.Flag.id, @event.Flag.value);
        }

        public Task HandleEventAsync(object? sender, UnturnedPlayerDisconnectedEvent @event)
        {
            _dispatchService.RemovePlayerCooldowns(@event.Player.SteamId.m_SteamID);
            return Task.CompletedTask;
        }
    }
}
