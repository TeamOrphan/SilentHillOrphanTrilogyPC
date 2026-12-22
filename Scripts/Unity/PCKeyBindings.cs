using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentHillPort.Unity
{
    internal enum PCAction
    {
        Inventory, EquipOrUse, Reload, FirstAid, Map,
        Up, Right, Down, Left, Continue, Confirm, Back,
        Eye, Hand, Mouth, ItemInteraction, PageUp, PageDown, Home, End, Fullscreen, AtmospherePreset
    }

    // Shared by both titles and the game-selection screen; independent of save data.
    internal static class PCKeyBindings
    {
        private const string Prefix = "SilentHillPort.PCKeys.v1.";
        private static readonly KeyCode[,] Defaults =
        {
            { KeyCode.Tab, KeyCode.None }, { KeyCode.E, KeyCode.None },
            { KeyCode.R, KeyCode.None }, { KeyCode.F, KeyCode.None },
            { KeyCode.Q, KeyCode.None }, { KeyCode.W, KeyCode.UpArrow },
            { KeyCode.D, KeyCode.RightArrow }, { KeyCode.S, KeyCode.DownArrow },
            { KeyCode.A, KeyCode.LeftArrow }, { KeyCode.Space, KeyCode.None },
            { KeyCode.Return, KeyCode.KeypadEnter }, { KeyCode.Escape, KeyCode.None },
            { KeyCode.Alpha1, KeyCode.Keypad1 }, { KeyCode.Alpha2, KeyCode.Keypad2 },
            { KeyCode.Alpha3, KeyCode.Keypad3 }, { KeyCode.Alpha4, KeyCode.Keypad4 },
            { KeyCode.PageUp, KeyCode.None }, { KeyCode.PageDown, KeyCode.None },
            { KeyCode.Home, KeyCode.None }, { KeyCode.End, KeyCode.None },
            { KeyCode.F11, KeyCode.None }, { KeyCode.P, KeyCode.None }
        };
        private static KeyCode[,] bindings;
        internal static readonly PCAction[] Actions = (PCAction[])Enum.GetValues(typeof(PCAction));
        private static string Preference(PCAction action, int slot) => Prefix + action + "." + slot;

        private static void EnsureLoaded()
        {
            if (bindings != null) return;
            var loaded = (KeyCode[,])Defaults.Clone();
            var used = new HashSet<KeyCode>();
            foreach (var action in Actions)
            {
                for (int slot = 0; slot < 2; slot++)
                {
                    var key = (KeyCode)PlayerPrefs.GetInt(Preference(action, slot), (int)Defaults[(int)action, slot]);
                    if (action == PCAction.AtmospherePreset && slot == 0 &&
                        !PlayerPrefs.HasKey(Preference(action, slot)) && used.Contains(key))
                    {
                        foreach (KeyCode candidate in new[] { KeyCode.F10, KeyCode.F12 })
                        {
                            if (!used.Contains(candidate))
                            {
                                key = candidate;
                                break;
                            }
                        }
                        foreach (KeyCode candidate in Enum.GetValues(typeof(KeyCode)))
                        {
                            if (!used.Contains(key)) break;
                            if (Allowed(action, candidate) && !used.Contains(candidate))
                            {
                                key = candidate;
                                break;
                            }
                        }
                    }
                    if ((key == KeyCode.None && slot == 0) ||
                        (key != KeyCode.None && (!Allowed(action, key) || !used.Add(key))))
                    {
                        Reset();
                        return; // invalid/corrupt configuration: recover a usable layout
                    }
                    loaded[(int)action, slot] = key;
                }
            }
            bindings = loaded;
        }

        internal static bool Allowed(PCAction action, KeyCode key)
        {
            if (key == KeyCode.F8 || key == KeyCode.F9) return false;
            if (key == KeyCode.Escape) return action == PCAction.Back;
            int value = (int)key;
            // Keyboard keys only. No modifiers, mouse, joystick or OS keys.
            return Enum.IsDefined(typeof(KeyCode), key) &&
                (value >= 8 && value <= 127 || value >= 256 && value <= 296);
        }

        internal static KeyCode Get(PCAction action, int slot)
        {
            EnsureLoaded();
            return bindings[(int)action, slot];
        }

        internal static bool Down(PCAction action) => !PCGamepadInput.Active && RawDown(action);

        internal static bool RawDown(PCAction action)
        {
            var first = Get(action, 0);
            var second = Get(action, 1);
            return (first != KeyCode.None && Input.GetKeyDown(first)) ||
                (second != KeyCode.None && Input.GetKeyDown(second));
        }

        internal static bool TrySet(PCAction action, int slot, KeyCode key, out string error)
        {
            EnsureLoaded();
            error = null;
            if (key == KeyCode.None ? slot == 0 : !Allowed(action, key))
            {
                error = "That key is reserved or unavailable.";
                return false;
            }
            foreach (var other in Actions)
                for (int i = 0; i < 2; i++)
                    if (key != KeyCode.None && Get(other, i) == key && (other != action || i != slot))
                    {
                        error = "Key already assigned.";
                        return false;
                    }
            bindings[(int)action, slot] = key;
            PlayerPrefs.SetInt(Preference(action, slot), (int)key);
            PlayerPrefs.Save();
            return true;
        }

        internal static void Reset()
        {
            bindings = (KeyCode[,])Defaults.Clone();
            foreach (var action in Actions)
                for (int slot = 0; slot < 2; slot++) PlayerPrefs.DeleteKey(Preference(action, slot));
            PlayerPrefs.Save();
        }

        internal static string Label(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.None: return "—";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.RightArrow: return "→";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.Return: return "Enter";
                case KeyCode.KeypadEnter: return "Num Enter";
                default:
                    string name = key.ToString();
                    if (name.StartsWith("Alpha", StringComparison.Ordinal)) return name.Substring(5);
                    if (name.StartsWith("Keypad", StringComparison.Ordinal)) return "Num " + name.Substring(6);
                    return name;
            }
        }

        internal static string Describe(PCAction action)
        {
            string first = Label(Get(action, 0));
            var second = Get(action, 1);
            return second == KeyCode.None ? first : first + " / " + Label(second);
        }

        private static string KeyboardEquivalent(PadGlyph glyph)
        {
            switch(glyph)
            {
                case PadGlyph.South:return "Left-click";
                case PadGlyph.East:return "Right-click";
                case PadGlyph.West:case PadGlyph.LeftTrigger:return Describe(PCAction.EquipOrUse);
                case PadGlyph.North:return Describe(PCAction.Map);
                case PadGlyph.Select:case PadGlyph.Touchpad:return Describe(PCAction.Inventory);
                case PadGlyph.Start:return Describe(PCAction.Back);
                case PadGlyph.LeftShoulder:return Describe(PCAction.FirstAid);
                case PadGlyph.RightShoulder:return Describe(PCAction.Reload);
                case PadGlyph.RightTrigger:return "Left-click";
                case PadGlyph.RightStick:return "Mouse";
                case PadGlyph.LeftStick:case PadGlyph.Dpad:return Describe(PCAction.Up)+" / "+Describe(PCAction.Left)+" / "+Describe(PCAction.Down)+" / "+Describe(PCAction.Right);
                case PadGlyph.DpadUp:return Describe(PCAction.Up);
                case PadGlyph.DpadRight:return Describe(PCAction.Right);
                case PadGlyph.DpadDown:return Describe(PCAction.Down);
                case PadGlyph.DpadLeft:return Describe(PCAction.Left);
                default:return ControllerPromptAssets.Label(glyph);
            }
        }

        internal static string Format(string text)
        {
            if (text == null) return null;
            foreach (var action in Actions)
            {
                string token="{"+action+"}";
                if(text.Contains(token))text=text.Replace(token,PCGamepadInput.Active ? PCGamepadInput.Describe(action) ?? Describe(action) : Describe(action));
            }
            bool pad = PCGamepadInput.Active;
            text=text.Replace("{EquipWeapon}",pad?PCGamepadInput.EquipWeapon:Describe(PCAction.EquipOrUse))
                .Replace("{UseItem}",pad?PCGamepadInput.West:Describe(PCAction.EquipOrUse));
            if(text.Contains("{Pad:"))
                foreach(PadGlyph glyph in Enum.GetValues(typeof(PadGlyph)))
                {
                    string token="{Pad:"+glyph+"}";
                    if(text.Contains(token))text=text.Replace(token,pad?ControllerPromptAssets.Label(glyph):KeyboardEquivalent(glyph));
                }
            return text.Replace("{PrimaryClick}",pad?PCGamepadInput.South:"Left-click")
                .Replace("{SecondaryClick}",pad?PCGamepadInput.East:"Right-click")
                .Replace("{Cursor}",pad?"Right stick":"Mouse")
                .Replace("{Menu}",pad?PCGamepadInput.Start:Describe(PCAction.Back))
                .Replace("{FireTrigger}",pad?PCGamepadInput.Trigger:"Left-click");
        }
    }
}
