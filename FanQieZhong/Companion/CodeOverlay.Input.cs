using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace FanQieZhong.Companion;

public partial class CodeOverlay
{
    private const int WmInput = 0x00FF;
    private const int WmDeviceChange = 0x00FE;
    private const uint RidInput = 0x10000003;
    private const uint InputSink = 0x100;
    private const uint DeviceNotify = 0x2000;
    private const uint Remove = 1;
    private const int ExtendedStyle = -20;
    private const int Transparent = 0x20;
    private const int ToolWindow = 0x80;
    private const int NoActivate = 0x08000000;
    private const int KeyBreak = 1;
    private const int E0 = 2;
    private const int E1 = 4;
    private readonly HashSet<(nint Device, int Key)> _held = new();
    private HwndSource? _source;

    // 只有可见的代码模式悬浮窗接收输入。按物理位置点亮键帽，不解析字符。
    public bool StartInput()
    {
        if (!IsVisible || _positioning) return false;
        var handle = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(handle);
        _source.AddHook(WindowMessage);
        var device = new InputDevice(1, 6, InputSink | DeviceNotify, handle);
        if (RegisterRawInputDevices(in device, 1, (uint)Marshal.SizeOf<InputDevice>())) return true;

        _source.RemoveHook(WindowMessage);
        _source = null;
        return false;
    }

    private void StopInput()
    {
        if (_source == null) return;
        var device = new InputDevice(1, 6, Remove, 0);
        RegisterRawInputDevices(in device, 1, (uint)Marshal.SizeOf<InputDevice>());
        _source.RemoveHook(WindowMessage);
        _source = null;
        _held.Clear();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_positioning) return;
        var handle = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(handle, ExtendedStyle);
        SetWindowLong(handle, ExtendedStyle, style | Transparent | NoActivate | ToolWindow);
    }

    private nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmDeviceChange)
        {
            _held.RemoveWhere(item => item.Device == lParam);
            return 0;
        }
        if (message != WmInput || !IsVisible) return 0;

        uint size = (uint)Marshal.SizeOf<KeyboardPacket>();
        uint read = GetRawInputData(lParam, RidInput, out var input, ref size, (uint)Marshal.SizeOf<InputHeader>());
        if (read != size || input.Header.Type != 1 || input.ScanCode is 0 or 0xff || input.VirtualKey >= 255)
            return 0;

        int key = input.ScanCode & 0x7f;
        if ((input.Flags & E0) != 0) key |= 0x100;
        if ((input.Flags & E1) != 0) key |= 0x200;
        var physical = (input.Header.Device, key);
        if ((input.Flags & KeyBreak) != 0)
            _held.Remove(physical);
        else if (_held.Add(physical))
            PressKey(key);

        // 交还默认窗口过程处理，不拦截其他应用的键盘消息。
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct InputDevice(ushort page, ushort usage, uint flags, nint target)
    {
        public readonly ushort Page = page;
        public readonly ushort Usage = usage;
        public readonly uint Flags = flags;
        public readonly nint Target = target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputHeader
    {
        public uint Type, Size;
        public nint Device, Parameter;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardPacket
    {
        public InputHeader Header;
        public ushort ScanCode, Flags, Reserved, VirtualKey;
        public uint Message, Extra;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(in InputDevice device, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint data, uint command, out KeyboardPacket packet, ref uint size, uint headerSize);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint hwnd, int index, int value);
}
