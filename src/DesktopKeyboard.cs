using System.Runtime.InteropServices;
using System.Text;

internal sealed class DesktopKeyboard
{
    public const int InputMessage = 0x00FF;
    public bool Enabled { get; private set; }
    private readonly Dictionary<int, TypedKey> held = [];
    private readonly byte[] state = new byte[256];
    private readonly StringBuilder characters = new(12);

    public bool Enable(nint window)
    {
        var device = new RawDevice(1, 6, 0x100, window);
        Enabled = RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<RawDevice>());
        return Enabled;
    }

    public void Disable()
    {
        if (!Enabled) return;
        RegisterRawInputDevices([new RawDevice(1, 6, 1, 0)], 1, (uint)Marshal.SizeOf<RawDevice>());
        Enabled = false;
        held.Clear();
    }

    public TypedKey? Read(nint handle)
    {
        var size = (uint)Marshal.SizeOf<RawInput>();
        var result = GetRawInputData(handle, 0x10000003, out var input, ref size,
            (uint)Marshal.SizeOf<RawHeader>());
        if (result == uint.MaxValue || input.Header.Type != 1) return null;
        var key = input.Keyboard;
        var vk = key.VirtualKey;
        if (vk is 0 or >= 255) return null;
        var extended = (key.Flags & 2) != 0;
        int identity = key.MakeCode != 0
            ? key.MakeCode | ((key.Flags & 6) << 16)
            : vk | 0x10000;
        if ((key.Flags & 1) != 0)
        {
            if (!held.TryGetValue(identity, out var down)) return null;
            held.Remove(identity);
            return down with { Released = true };
        }
        if (held.ContainsKey(identity)) return null;
        bool alt = IsDown(0x12);
        bool altGraph = IsDown(0xA5) && IsDown(0x11);
        bool shortcut = IsDown(0x5B) || IsDown(0x5C) || (!altGraph && (IsDown(0x11) || alt));
        if (shortcut && vk is not (0x11 or 0x12 or 0x5B or 0x5C or 0xA2 or 0xA3 or 0xA4 or 0xA5)) return null;

        var code = CodeOf(vk, key.MakeCode, extended);
        var text = SpecialValue(vk);
        if (text is null)
        {
            Array.Clear(state, 0, state.Length);
            foreach (var modifier in Modifiers) state[modifier] = (byte)(IsDown(modifier) ? 128 : 0);
            foreach (var toggle in Toggles) state[toggle] = (byte)(GetKeyState(toggle) & 1);
            state[vk] |= 128;
            var thread = GetWindowThreadProcessId(GetForegroundWindow(), 0);
            var layout = GetKeyboardLayout(thread);
            characters.Clear();
            var length = ToUnicodeEx(vk, key.MakeCode, state, characters, characters.Capacity, 4, layout);
            if (length <= 0) return null;
            text = characters.ToString();
            if (text.Any(char.IsControl)) return null;
        }
        int physicalKey = vk switch
        {
            0x10 => key.MakeCode == 0x36 ? 0xA1 : 0xA0,
            0x11 => extended ? 0xA3 : 0xA2,
            0x12 => extended ? 0xA5 : 0xA4,
            _ => vk
        };
        var resultKey = new TypedKey(identity, code, text, false, physicalKey);
        held.Add(identity, resultKey);
        return resultKey;
    }

    public void Forget(int identity) => held.Remove(identity);

    private static bool IsDown(int virtualKey) => GetAsyncKeyState(virtualKey) < 0;
    private static readonly int[] Modifiers = [0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5];
    private static readonly int[] Toggles = [0x14, 0x90, 0x91];

    private static string CodeOf(ushort vk, ushort scan, bool extended)
    {
        if (vk is >= 0x41 and <= 0x5A) return $"Key{(char)vk}";
        if (vk is >= 0x30 and <= 0x39) return $"Digit{(char)vk}";
        if (vk is >= 0x60 and <= 0x69) return $"Numpad{vk - 0x60}";
        return vk switch
        {
            0x0D => extended ? "NumpadEnter" : "Enter",
            0x10 => scan == 0x36 ? "ShiftRight" : "ShiftLeft",
            0x11 => extended ? "ControlRight" : "ControlLeft",
            0x12 => extended ? "AltRight" : "AltLeft",
            0xA0 => "ShiftLeft", 0xA1 => "ShiftRight",
            0xA2 => "ControlLeft", 0xA3 => "ControlRight",
            0xA4 => "AltLeft", 0xA5 => "AltRight",
            0x5B => "MetaLeft", 0x5C => "MetaRight",
            0xBA => "Semicolon", 0xBB => "Equal", 0xBC => "Comma", 0xBD => "Minus",
            0xBE => "Period", 0xBF => "Slash", 0xC0 => "Backquote",
            0xDB => "BracketLeft", 0xDC or 0xE2 => "Backslash", 0xDD => "BracketRight", 0xDE => "Quote",
            0x6A => "NumpadMultiply", 0x6B => "NumpadAdd", 0x6D => "NumpadSubtract",
            0x6E => "NumpadDecimal", 0x6F => "NumpadDivide",
            0x20 => "Space",
            _ => SpecialValue(vk) ?? ""
        };
    }

    private static string? SpecialValue(ushort vk) => vk switch
    {
        0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x10 or 0xA0 or 0xA1 => "Shift",
        0x11 or 0xA2 or 0xA3 => "Control", 0x12 or 0xA4 or 0xA5 => "Alt", 0x14 => "CapsLock", 0x1B => "Escape",
        0x21 => "PageUp", 0x22 => "PageDown", 0x23 => "End", 0x24 => "Home",
        0x25 => "ArrowLeft", 0x26 => "ArrowUp", 0x27 => "ArrowRight", 0x28 => "ArrowDown",
        0x2D => "Insert", 0x2E => "Delete", 0x5B or 0x5C => "Meta",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        _ => null
    };

    public sealed record TypedKey(int Identity, string Code, string Value, bool Released, int PhysicalKey);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct RawDevice(ushort UsagePage, ushort Usage, uint Flags, nint Window);

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader
    {
        public uint Type, Size;
        public nint Device, WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboard
    {
        public ushort MakeCode, Flags, Reserved, VirtualKey;
        public uint Message, ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInput
    {
        public RawHeader Header;
        public RawKeyboard Keyboard;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices([In] RawDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(nint input, uint command, out RawInput data, ref uint size, uint headerSize);

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, nint processId);
    [DllImport("user32.dll")] private static extern nint GetKeyboardLayout(uint thread);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint key, uint scan, byte[] keyState, StringBuilder output,
        int capacity, uint flags, nint keyboardLayout);
}
