using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public enum KeyboardAction
{
    MoveForward, MoveBackward, MoveLeft, MoveRight, Jump, Sneak, Interact,
    Inventory, RotateItem, UseItem, QuickSlot1, QuickSlot2, QuickSlot3, QuickSlot4, QuickSlot5
}

public sealed class KeyboardBindings
{
    internal const int ActionCount = (int)KeyboardAction.QuickSlot5 + 1;
    private const string PrefsKey = "nutnut.settings.keyboardBindings";
    private static readonly KeyboardBindings Defaults = new KeyboardBindings(new[]
    {
        Key.W, Key.S, Key.A, Key.D, Key.Space, Key.LeftShift, Key.E,
        Key.I, Key.R, Key.F, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5
    });

    private static KeyboardBindings current;
    private static KeyboardBindings saved;
    private readonly Key[] keys;

    private KeyboardBindings(Key[] keys) => this.keys = keys;

    internal static KeyboardBindings Current => current ?? (current = saved = Load());
    internal static KeyboardBindings Default => Defaults;
    internal static bool HasUnsavedChanges => !Current.HasSameKeys(saved);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => current = saved = null;

    internal static KeyboardAction QuickSlot(int index) => (KeyboardAction)((int)KeyboardAction.QuickSlot1 + index);

    internal static KeyControl Control(KeyboardAction action) => Keyboard.current?[Current.keys[(int)action]];
    internal static bool Pressed(KeyboardAction action) => Control(action)?.wasPressedThisFrame == true;
    internal static bool Held(KeyboardAction action) => Control(action)?.isPressed == true;

    internal static Vector2 ReadMovement() => Vector2.ClampMagnitude(new Vector2(
        Axis(KeyboardAction.MoveRight, KeyboardAction.MoveLeft),
        Axis(KeyboardAction.MoveForward, KeyboardAction.MoveBackward)), 1f);

    private static int Axis(KeyboardAction positive, KeyboardAction negative) =>
        (Held(positive) ? 1 : 0) - (Held(negative) ? 1 : 0);

    internal static bool CanBind(Key key) => key > Key.None && (int)key <= Keyboard.KeyCount &&
        key != Key.Escape && (key < Key.F1 || key > Key.F12);

    internal static bool AllowsDebugShortcut(Key key) => !SettingsController.IsOpen && Array.IndexOf(Current.keys, key) < 0;

    internal KeyboardBindings WithKey(KeyboardAction action, Key key)
    {
        int index = (int)action;
        if (keys[index] == key) return this;

        var updated = (Key[])keys.Clone();
        int previousOwner = Array.IndexOf(updated, key);
        if (previousOwner >= 0) updated[previousOwner] = keys[index];
        updated[index] = key;
        return new KeyboardBindings(updated);
    }

    internal bool HasSameKeys(KeyboardBindings other)
    {
        if (ReferenceEquals(this, other)) return true;
        for (int i = 0; i < keys.Length; i++)
            if (keys[i] != other.keys[i]) return false;
        return true;
    }

    internal static void Apply(KeyboardBindings bindings)
    {
        if (!Current.HasSameKeys(bindings)) current = bindings;
    }

    internal static void Save()
    {
        var active = Current;
        if (!active.HasSameKeys(saved))
            PlayerPrefs.SetString(PrefsKey, string.Join(",", Array.ConvertAll(active.keys, key => (int)key)));
        saved = active;
    }

    private static KeyboardBindings Load()
    {
        var entries = PlayerPrefs.GetString(PrefsKey, string.Empty).Split(',');
        if (entries.Length != ActionCount) return Defaults;

        var loaded = new Key[ActionCount];
        for (int i = 0; i < loaded.Length; i++)
        {
            if (!int.TryParse(entries[i], out int value) || !CanBind((Key)value) ||
                Array.IndexOf(loaded, (Key)value, 0, i) >= 0)
                return Defaults;
            loaded[i] = (Key)value;
        }
        return new KeyboardBindings(loaded);
    }

    internal string Label(KeyboardAction action)
    {
        Key key = keys[(int)action];
        string label = Keyboard.current?[key].displayName;
        if (!string.IsNullOrEmpty(label)) return label;
        string fallback = key.ToString();
        return key >= Key.Digit1 && key <= Key.Digit0 ? fallback.Substring(5) : fallback;
    }

    internal string QuickLabel(int index) => ShortLabel(QuickSlot(index));

    internal string ShortLabel(KeyboardAction action)
    {
        Key key = keys[(int)action];
        switch (key)
        {
            case Key.UpArrow: return "↑";
            case Key.DownArrow: return "↓";
            case Key.LeftArrow: return "←";
            case Key.RightArrow: return "→";
            case Key.LeftShift: return "LShift";
            case Key.RightShift: return "RShift";
            case Key.LeftCtrl: return "LCtrl";
            case Key.RightCtrl: return "RCtrl";
            case Key.LeftAlt: return "LAlt";
            case Key.RightAlt: return "RAlt";
            case Key.Backspace: return "Bksp";
            case Key.Delete: return "Del";
            case Key.Insert: return "Ins";
            case Key.PageUp: return "PgUp";
            case Key.PageDown: return "PgDn";
            default: return Label(action);
        }
    }
}
