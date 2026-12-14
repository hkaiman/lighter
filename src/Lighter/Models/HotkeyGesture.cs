using System.Windows.Input;

namespace Lighter.Models;

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}

public sealed class HotkeyGesture
{
    private const uint ModNoRepeat = 0x4000;

    private static readonly Dictionary<string, uint> KeysByName = BuildKeysByName();
    private static readonly Dictionary<uint, string> NamesByKey = KeysByName
        .GroupBy(pair => pair.Value)
        .ToDictionary(group => group.Key, group => group.First().Key);

    public HotkeyModifiers Modifiers { get; set; }
    public uint VirtualKey { get; set; }

    public bool IsEmpty => VirtualKey == 0;
    public bool IsValid => !IsEmpty && (Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0;

    public string Display
    {
        get
        {
            if (IsEmpty)
            {
                return "None";
            }

            var parts = new List<string>();
            if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
            if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");

            parts.Add(NamesByKey.TryGetValue(VirtualKey, out var name) ? name : $"VK{VirtualKey:X2}");
            return string.Join("+", parts);
        }
    }

    public uint RegisterModifiers => (uint)Modifiers | ModNoRepeat;

    public HotkeyGesture Clone() => new() { Modifiers = Modifiers, VirtualKey = VirtualKey };

    public bool SameAs(HotkeyGesture other) => Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;

    public static HotkeyGesture Empty() => new();

    public static HotkeyGesture MasterUpDefault() => Create(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x26);
    public static HotkeyGesture MasterDownDefault() => Create(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x28);
    public static HotkeyGesture ToggleWindowDefault() => Create(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x4C);

    public static HotkeyGesture Create(HotkeyModifiers modifiers, uint virtualKey)
        => new() { Modifiers = modifiers, VirtualKey = virtualKey };

    public static HotkeyGesture Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return Empty();
        }

        var modifiers = HotkeyModifiers.None;
        uint virtualKey = 0;

        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "win":
                case "windows":
                    modifiers |= HotkeyModifiers.Win;
                    break;
                default:
                    if (!KeysByName.TryGetValue(part, out virtualKey))
                    {
                        return Empty();
                    }

                    break;
            }
        }

        return new HotkeyGesture { Modifiers = modifiers, VirtualKey = virtualKey };
    }

    public static HotkeyGesture FromKey(ModifierKeys modifiers, Key key)
    {
        if (key == Key.None || IsModifierKey(key))
        {
            return Empty();
        }

        var hotkeyModifiers = HotkeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) hotkeyModifiers |= HotkeyModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) hotkeyModifiers |= HotkeyModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) hotkeyModifiers |= HotkeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) hotkeyModifiers |= HotkeyModifiers.Win;

        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        var gesture = new HotkeyGesture { Modifiers = hotkeyModifiers, VirtualKey = virtualKey };
        return gesture.IsValid ? gesture : Empty();
    }

    public static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl
        or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift
        or Key.LWin or Key.RWin
        or Key.System;

    private static Dictionary<string, uint> BuildKeysByName()
    {
        var keys = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);

        for (var c = 'A'; c <= 'Z'; c++)
        {
            keys[c.ToString()] = (uint)c;
        }

        for (var digit = '0'; digit <= '9'; digit++)
        {
            keys[digit.ToString()] = (uint)digit;
        }

        for (uint i = 1; i <= 24; i++)
        {
            keys[$"F{i}"] = 0x70u + i - 1;
        }

        keys["Up"] = 0x26;
        keys["Down"] = 0x28;
        keys["Left"] = 0x25;
        keys["Right"] = 0x27;
        keys["Home"] = 0x24;
        keys["End"] = 0x23;
        keys["PageUp"] = 0x21;
        keys["PageDown"] = 0x22;
        keys["Insert"] = 0x2D;
        keys["Delete"] = 0x2E;
        keys["Space"] = 0x20;
        keys["Tab"] = 0x09;
        keys["Enter"] = 0x0D;
        keys["Backspace"] = 0x08;
        keys["Escape"] = 0x1B;
        keys["PrintScreen"] = 0x2C;
        keys["Pause"] = 0x13;
        keys["VolumeMute"] = 0xAD;
        keys["VolumeDown"] = 0xAE;
        keys["VolumeUp"] = 0xAF;
        keys["MediaNext"] = 0xB0;
        keys["MediaPrev"] = 0xB1;
        keys["MediaStop"] = 0xB2;
        keys["MediaPlayPause"] = 0xB3;

        for (uint i = 0; i <= 9; i++)
        {
            keys[$"NumPad{i}"] = 0x60u + i;
        }

        keys["NumMultiply"] = 0x6A;
        keys["NumAdd"] = 0x6B;
        keys["NumSubtract"] = 0x6D;
        keys["NumDecimal"] = 0x6E;
        keys["NumDivide"] = 0x6F;

        return keys;
    }
}

