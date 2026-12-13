using System;

namespace SilentHillPort.Core
{
    public sealed class Orphan2RoomRuntime : RoomRuntime
    {
        protected override CombatController CreateCombat(Action<string> trace)
        {
            return new Orphan2CombatRuntime(this, trace);
        }

        protected override bool AdvanceSpecialRoom()
        {
            return ((Orphan2CombatRuntime)Combat).Advance();
        }

        public override void RequestWeaponTargetBypass()
        {
            if (!Busy && Error == null)
                ((Orphan2CombatRuntime)Combat).RequestWeaponTargetBypass();
        }

        protected override void OnNativePresentation(int opcode)
        {
            ((Orphan2CombatRuntime)Combat).NativeOpcode(opcode);
        }

        protected override bool NativeTitlePending => ((Orphan2CombatRuntime)Combat).TitleRequested;
        protected override string FirstAidGraphic => "cp";

        public bool ConsumeTitleRequest()
        {
            return ((Orphan2CombatRuntime)Combat).Controller.ConsumeTitleRequest();
        }

        public bool ToggleCombatBypass()
        {
            return ((Orphan2CombatRuntime)Combat).ToggleDebugBypass();
        }

        protected override bool UsesOriginalCombat => false;
        protected override bool UsesPaintingTimer => false;

        public Orphan2RoomRuntime(RoomDatabase rooms, ScriptDatabase scripts,
            LocalizationDatabase localization, Action<string> trace)
            : base(rooms, scripts, localization, trace)
        {
            // Retain the base presentation dispatcher (audio, checkpoint,
            // native mode changes). Observe the sequel damage effect once.
            var originalPresentation = Scheduler.Host.Presentation;
            Scheduler.Host.Presentation = (context, opcode, operands) =>
            {
                originalPresentation?.Invoke(context, opcode, operands);
                if (opcode == 45)
                    ((Orphan2CombatRuntime)Combat).CaptureDamageEffect(context, operands);
            };
        }

        protected override ScriptRuntimeHost CreateHost(GameState state,
            LocalizationDatabase localization, Action<string> trace)
        {
            return new Orphan2ScriptRuntimeHost(state, localization, trace);
        }

        // The original setup transition enters Lucas's tutorial (control).
        // Its original slot-7 script owns the transition to startLucasPlot.
    }
}
