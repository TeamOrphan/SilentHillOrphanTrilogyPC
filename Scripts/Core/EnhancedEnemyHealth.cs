using System;

namespace SilentHillPort.Core
{
    // PC-only metadata stored in the existing checkpoint variable dictionary.
    // The native health variable remains authoritative for damage and defeat.
    public static class EnhancedEnemyHealth
    {
        public static string Marker(string healthKey) => "pc_enhanced_hp_" + healthKey;

        public static object PreserveEntryAssignment(GameState state, int slot, string healthKey, object next)
        {
            if (slot != 7 || string.IsNullOrEmpty(healthKey) || !state.Variables.ContainsKey(healthKey)) return next;
            int maximum = ScriptValue.Int(state.Get(Marker(healthKey)));
            if (maximum > 0 && (next is int || next is string) &&
                int.TryParse(ScriptValue.Str(next), out int value) && value == maximum - 1)
                return state.Get(healthKey);
            return next;
        }

        public static int Initialize(GameState state, string healthKey, int nativeMaximum, bool enabled)
        {
            if (string.IsNullOrEmpty(healthKey) || healthKey == "0") return nativeMaximum;
            int current = ScriptValue.Int(state.Get(healthKey));
            string marker = Marker(healthKey);
            int maximum = ScriptValue.Int(state.Get(marker));
            if (maximum > 0) return maximum;
            if (!enabled || current <= 0) return nativeMaximum;
            maximum = Math.Max(nativeMaximum, current) + 1;
            state.Set(healthKey, current + 1);
            state.Set(marker, maximum);
            return maximum;
        }
    }
}
