using System;

namespace SilentHillPort.Core
{
    public sealed class Orphan2ScriptRuntimeHost : ScriptRuntimeHost
    {
        public Orphan2ScriptRuntimeHost(GameState state, LocalizationDatabase localization,
            Action<string> trace) : base(state, localization, trace)
        {
        }

        protected override void OnTitleReset(ScriptExecutionContext context, object[] operands)
        {
            Presentation?.Invoke(context, 38, operands);
        }

        public override bool CanSkipOpening(ScriptExecutionContext context, GameState state)
        {
            return state.Get("setSkip") == "1";
        }

        protected override bool RequiresBlockingPopup(string script, string key)
        {
            return false;
        }
    }
}
