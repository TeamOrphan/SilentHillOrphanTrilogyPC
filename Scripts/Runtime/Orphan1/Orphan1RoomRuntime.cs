using System;

namespace SilentHillPort.Core
{
    public sealed class Orphan1RoomRuntime : RoomRuntime
    {
        protected override CombatController CreateCombat(Action<string> trace)
        {
            return new Orphan1CombatRuntime(this, trace);
        }

        protected override bool UsesOriginalCombat => true;
        protected override bool UsesPaintingTimer => true;

        public Orphan1RoomRuntime(RoomDatabase rooms, ScriptDatabase scripts,
            LocalizationDatabase localization, Action<string> trace)
            : base(rooms, scripts, localization, trace)
        {
            var originalPresentation = Scheduler.Host.Presentation;
            Scheduler.Host.Presentation = (context, opcode, operands) =>
            {
                originalPresentation?.Invoke(context, opcode, operands);
                if (opcode == 45)
                    ((Orphan1CombatRuntime)Combat).CaptureDamageEffect(context, operands);
            };
        }

        protected override ScriptRuntimeHost CreateHost(GameState state,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan1ScriptRuntimeHost(state, localization, trace);
        }
    }
}
