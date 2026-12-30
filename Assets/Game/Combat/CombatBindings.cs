using System;
using NarutoGame.VerticalSlice;
using UnityEngine;

namespace NarutoGame.Combat
{
    internal enum CombatAction { Light, Heavy, Kunai, Skill, Ultimate, Guard, Dodge }

    internal sealed class CombatBindings
    {
        const string Pref = "NarutoVS_CombatKeys_v1";
        static readonly KeyCode[] Defaults = {
            KeyCode.J, KeyCode.K, KeyCode.R, KeyCode.E, KeyCode.Q, KeyCode.T, KeyCode.C
        };
        static readonly CombatBindings Fallback = new CombatBindings();
        internal static CombatBindings Current => VerticalSliceAnimeHUD.Instance
            ? VerticalSliceAnimeHUD.Instance.Bindings : Fallback;

        readonly KeyCode[] keys = (KeyCode[])Defaults.Clone();
        readonly string[] labels = new string[Defaults.Length];
        internal KeyCode this[CombatAction action] => keys[(int)action];
        internal string Label(CombatAction action) => labels[(int)action] ??= Format(this[action]);

        static string Format(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)key-(int)KeyCode.Alpha0).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "N" + ((int)key-(int)KeyCode.Keypad0);
            return key.ToString();
        }

        static bool Allowed(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9 ||
                key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return true;
            return key >= KeyCode.A && key <= KeyCode.Z &&
                key != KeyCode.W && key != KeyCode.A && key != KeyCode.S && key != KeyCode.D &&
                key != KeyCode.F && key != KeyCode.G && key != KeyCode.H && key != KeyCode.M;
        }

        // A legacy shortcut must never fire another skill after it becomes a primary key.
        internal bool ShortcutFree(KeyCode key) => Array.IndexOf(keys, key) < 0;
        internal bool ShortcutDown(KeyCode key) => Input.GetKeyDown(key) && ShortcutFree(key);

        internal bool Assign(CombatAction action, KeyCode key, out CombatAction? swapped)
        {
            swapped = null;
            if (!Allowed(key)) return false;
            int index = (int)action;
            int other = Array.IndexOf(keys, key);
            if (other == index) return true;
            if (other >= 0)
            {
                swapped = (CombatAction)other;
                keys[other] = keys[index];
                labels[other] = null;
            }
            keys[index] = key;
            labels[index] = null;
            return true;
        }

        internal void Reset()
        {
            Defaults.CopyTo(keys, 0);
            Array.Clear(labels, 0, labels.Length);
        }

        internal string Encode() => string.Join(",", Array.ConvertAll(keys, key => (int)key));
        internal void Load() => Restore(PlayerPrefs.GetString(Pref, ""));
        internal void Save()
        {
            PlayerPrefs.SetString(Pref, Encode());
            PlayerPrefs.Save();
        }

        internal void Restore(string data)
        {
            Reset();
            var fields = data.Split(',');
            if (fields.Length != keys.Length) return;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!int.TryParse(fields[i], out int number) || !Allowed((KeyCode)number) ||
                    Array.IndexOf(keys, (KeyCode)number, 0, i) >= 0)
                {
                    Reset();
                    return;
                }
                keys[i] = (KeyCode)number;
            }
        }
    }
}
