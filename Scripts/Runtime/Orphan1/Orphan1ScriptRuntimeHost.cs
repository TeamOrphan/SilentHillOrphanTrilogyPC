using System;

namespace SilentHillPort.Core
{
    public sealed class Orphan1ScriptRuntimeHost : ScriptRuntimeHost
    {
        public Orphan1ScriptRuntimeHost(GameState state, LocalizationDatabase localization,
            Action<string> trace) : base(state, localization, trace)
        {
        }

        public override bool CanSkipOpening(ScriptExecutionContext context, GameState state)
        {
            return context.Script.Id == "gc";
        }

        protected override bool RequiresBlockingPopup(string script, string key)
        {
            return (script == "96" && key == "$a4") ||
                ((script == "9q" || script == "dy") && key == "$5h");
        }
    }
}
