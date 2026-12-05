using System;
using Cysharp.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NPCCommands.OpenMod.Services;
using OpenMod.API.Plugins;
using OpenMod.Unturned.Plugins;

[assembly: PluginMetadata("NPCCommands.OpenMod", DisplayName = "NPCCommands", Description = "Executes configured commands when NPC quest flags reach target values.")]

namespace NPCCommands.OpenMod
{
    public class NPCCommandsPlugin : OpenModUnturnedPlugin
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<NPCCommandsPlugin> _logger;
        private readonly IQuestDispatchService _dispatchService;

        public NPCCommandsPlugin(
            IConfiguration configuration,
            ILogger<NPCCommandsPlugin> logger,
            IQuestDispatchService dispatchService,
            IServiceProvider serviceProvider) : base(serviceProvider)
        {
            _configuration = configuration;
            _logger = logger;
            _dispatchService = dispatchService;
        }

        protected override UniTask OnLoadAsync()
        {
            _dispatchService.ReloadBindings();
            if (_configuration.GetValue("debugMode", false))
            {
                _logger.LogInformation("NPCCommands.OpenMod loaded.");
            }
            return UniTask.CompletedTask;
        }

        protected override UniTask OnUnloadAsync()
        {
            if (_configuration.GetValue("debugMode", false))
            {
                _logger.LogInformation("NPCCommands.OpenMod unloaded.");
            }
            return UniTask.CompletedTask;
        }
    }
}
