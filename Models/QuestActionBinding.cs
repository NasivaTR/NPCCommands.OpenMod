using System.Collections.Generic;

namespace NPCCommands.OpenMod.Models
{
    public sealed class QuestActionBinding
    {
        public ushort QuestFlagId { get; set; }
        public short TargetValue { get; set; }
        public bool MatchAnyValue { get; set; }
        public bool RunAsConsole { get; set; } = true;
        public double CooldownSeconds { get; set; }
        public bool ResetFlagAfterTrigger { get; set; }
        public string RequiredPermission { get; set; } = string.Empty;
        public List<string> CommandLines { get; set; } = new List<string>();
    }
}
