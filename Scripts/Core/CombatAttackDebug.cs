using System;

namespace SilentHillPort.Core
{
    // Observational record only: does not drive combat damage or timing.
    // Retaining the VM context lets delayed slot-27 health writes appear as
    // they execute, even when the hit script yields to a timer or dialogue.
    public sealed class CombatAttackDebug
    {
        private readonly ScriptExecutionContext context;
        private readonly int? before, after;
        private readonly string outcome;
        public int? MaximumHealth { get; }
        public bool Critical { get; }
        public float Multiplier { get; }

        private CombatAttackDebug(string outcome, int? before, int? after, int? maximum,
            bool critical, float multiplier, ScriptExecutionContext context = null)
        {
            this.outcome = outcome;
            this.before = before;
            this.after = after;
            this.context = context;
            MaximumHealth = maximum;
            Critical = critical;
            Multiplier = multiplier;
        }

        public static CombatAttackDebug FromScript(ScriptExecutionContext context, int before,
            int maximum, bool critical, float multiplier)
        {
            return new CombatAttackDebug(null, Math.Max(0, before), null,
                maximum > 0 ? (int?)maximum : null, critical, multiplier, context);
        }

        public static CombatAttackDebug Resolved(int before, int after, int maximum, bool critical, float multiplier)
        {
            return new CombatAttackDebug(null, Math.Max(0, before), Math.Max(0, after), maximum,
                critical, multiplier);
        }

        public static CombatAttackDebug Miss(int? health, int? maximum)
        {
            return new CombatAttackDebug("Miss", health, health, maximum, false, 1f);
        }

        public static CombatAttackDebug TargetHit()
        {
            return new CombatAttackDebug("Target Hit", null, null, null, false, 1f);
        }

        public bool Pending => context != null && !context.ObservedEnemyHealth.HasValue &&
            (context.Status == ExecutionStatus.Running || context.Status == ExecutionStatus.WaitingTimer ||
             context.Status == ExecutionStatus.WaitingUI);

        public bool Faulted => context != null && context.Status == ExecutionStatus.Faulted;
        public int? RemainingHealth => context?.ObservedEnemyHealth ?? after ?? (Pending || Faulted ? null : before);
        public int? Damage => outcome == "Miss" ? 0 : before.HasValue && RemainingHealth.HasValue
            ? (int?)Math.Max(0, before.Value - RemainingHealth.Value) : null;
        public string Result => outcome ?? (Faulted ? "Script Error" : Pending ? "Attack Pending" :
            Damage.GetValueOrDefault() == 0 ? "No Damage" : Critical ? "Critical Hit" : "Normal Hit");
    }
}
