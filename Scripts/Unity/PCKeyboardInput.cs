using UnityEngine;

namespace SilentHillPort.Unity
{
    // Sample edges once per Update. No held-key repeats, and at most one
    // contextual gameplay action is dispatched from the snapshot.
    internal struct PCKeyboardInput
    {
        public int Direction;
        public int PageDelta;
        public int Interaction;
        public bool Inventory, EquipOrUse, WeaponTrigger, Reload, FirstAid, Map;
        public bool Continue, Confirm, Escape, Home, End, Fullscreen, Debug, Bypass;
        public int AtmosphereCycle;

        private static bool Down(PCAction action) => PCKeyBindings.Down(action);

        public static PCKeyboardInput Read()
        {
            var keys = new PCKeyboardInput
            {
                Direction = Down(PCAction.Up) ? 0 :
                    Down(PCAction.Right) ? 1 :
                    Down(PCAction.Down) ? 2 :
                    Down(PCAction.Left) ? 3 : -1,
                PageDelta = Down(PCAction.PageUp) ? -1 : Down(PCAction.PageDown) ? 1 : 0,
                Interaction = Down(PCAction.Eye) ? 1 :
                    Down(PCAction.Hand) ? 2 :
                    Down(PCAction.Mouth) ? 3 :
                    Down(PCAction.ItemInteraction) ? 4 : 0,
                Inventory = Down(PCAction.Inventory),
                EquipOrUse = Down(PCAction.EquipOrUse),
                Reload = Down(PCAction.Reload),
                FirstAid = Down(PCAction.FirstAid),
                Map = Down(PCAction.Map),
                Continue = Down(PCAction.Continue),
                Confirm = Down(PCAction.Confirm),
                Escape = Down(PCAction.Back),
                Home = Down(PCAction.Home),
                End = Down(PCAction.End),
                Fullscreen = Down(PCAction.Fullscreen),
                AtmosphereCycle = Down(PCAction.AtmospherePreset) ?
                    (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1) : 0,
                Debug = !PCGamepadInput.Active && Input.GetKeyDown(KeyCode.F8),
                Bypass = !PCGamepadInput.Active && Input.GetKeyDown(KeyCode.F9)
            };
            PCGamepadInput.Merge(ref keys);
            return keys;
        }
    }
}
