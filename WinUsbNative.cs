using System;
using System.Runtime.InteropServices;

namespace KeyboardStreamDeck
{

    internal static class WinUsbNative
    {

        public static Guid GUID_DEVINTERFACE_USB_DEVICE = LoadGuidFromFileOrDefault();

        public static void UpdateDeviceGuid(string newGuidText)
        {
            string cleaned = newGuidText.Trim().Trim('{', '}');
            if (!Guid.TryParse(cleaned, out Guid parsed))
                throw new FormatException("GUID khng ng nh dng. V d hp l: A62E6EE1-CEA5-40EE-AB83-F8F33416CB6B");

            GUID_DEVINTERFACE_USB_DEVICE = parsed;

            string filePath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "device_guid.txt");
            System.IO.File.WriteAllText(filePath, parsed.ToString());
        }

        private static Guid LoadGuidFromFileOrDefault()
        {
            const string DEFAULT_GUID = "A62E6EE1-CEA5-40EE-AB83-F8F33416CB6B";
            string filePath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "device_guid.txt");

            try
            {
                if (System.IO.File.Exists(filePath))
                {
                    string text = System.IO.File.ReadAllText(filePath).Trim();
                    text = text.Trim('{', '}');
                    if (Guid.TryParse(text, out Guid parsed))
                        return parsed;
                }
            }
            catch {  }

            try
            {
                if (!System.IO.File.Exists(filePath))
                    System.IO.File.WriteAllText(filePath, DEFAULT_GUID);
            }
            catch {  }

            return new Guid(DEFAULT_GUID);
        }

        public const uint DIGCF_PRESENT         = 0x00000002;
        public const uint DIGCF_DEVICEINTERFACE = 0x00000010;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        public const uint GENERIC_READ       = 0x80000000;
        public const uint GENERIC_WRITE      = 0x40000000;
        public const uint FILE_SHARE_READ    = 0x00000001;
        public const uint FILE_SHARE_WRITE   = 0x00000002;
        public const uint OPEN_EXISTING      = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;

        public const uint AUTO_CLEAR_STALL   = 0x02;
        public const uint RAW_IO             = 0x07;
        public const uint AUTO_SUSPEND       = 0x81;
        public const uint SUSPEND_DELAY      = 0x83;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public uint   cbSize;
            public Guid   InterfaceClassGuid;
            public uint   Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct WINUSB_SETUP_PACKET
        {
            public byte   RequestType;
            public byte   Request;
            public ushort Value;
            public ushort Index;
            public ushort Length;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(
            ref Guid   ClassGuid,
            string?    Enumerator,
            IntPtr     hwndParent,
            uint       Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr                       DeviceInfoSet,
            IntPtr                       DeviceInfoData,
            ref Guid                     InterfaceClassGuid,
            uint                         MemberIndex,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr                       DeviceInfoSet,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
            IntPtr                       DeviceInterfaceDetailData,
            uint                         DeviceInterfaceDetailDataSize,
            out uint                     RequiredSize,
            IntPtr                       DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr CreateFile(
            string  lpFileName,
            uint    dwDesiredAccess,
            uint    dwShareMode,
            IntPtr  lpSecurityAttributes,
            uint    dwCreationDisposition,
            uint    dwFlagsAndAttributes,
            IntPtr  hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_Initialize(
            IntPtr      DeviceHandle,
            out IntPtr  InterfaceHandle);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_Free(IntPtr InterfaceHandle);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_ControlTransfer(
            IntPtr              InterfaceHandle,
            WINUSB_SETUP_PACKET SetupPacket,
            IntPtr              Buffer,
            uint                BufferLength,
            out uint            LengthTransferred,
            IntPtr              Overlapped);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_ReadPipe(
            IntPtr   InterfaceHandle,
            byte     PipeID,
            byte[]   Buffer,
            uint     BufferLength,
            out uint LengthTransferred,
            IntPtr   Overlapped);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_SetPipePolicy(
            IntPtr   InterfaceHandle,
            byte     PipeID,
            uint     PolicyType,
            uint     ValueLength,
            ref byte Value);

        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_SetPowerPolicy(
            IntPtr   InterfaceHandle,
            uint     PolicyType,
            uint     ValueLength,
            ref byte Value);

        // ── Pipe Discovery API ──────────────────────────────────────────────────
        // UsbdPipeTypeInterrupt = 3 (Control=0, Isochronous=1, Bulk=2, Interrupt=3)
        public const uint USBD_PIPE_TYPE_INTERRUPT = 3;

        /// <summary>
        /// Mô tả một interface USB (bNumEndpoints, bInterfaceClass, v.v.)
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct USB_INTERFACE_DESCRIPTOR
        {
            public byte bLength;
            public byte bDescriptorType;
            public byte bInterfaceNumber;
            public byte bAlternateSetting;
            public byte bNumEndpoints;
            public byte bInterfaceClass;
            public byte bInterfaceSubClass;
            public byte bInterfaceProtocol;
            public byte iInterface;
        }

        /// <summary>
        /// Thông tin về một pipe (endpoint) của WinUSB.
        /// PipeId: bit7=1 → IN direction (đọc từ thiết bị về máy).
        /// MaximumPacketSize: kích thước gói tối đa (8/16/32 byte với keyboard).
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct WINUSB_PIPE_INFORMATION
        {
            public uint   PipeType;            // 3 = Interrupt
            public byte   PipeId;              // bit7=1 → IN
            public ushort MaximumPacketSize;
            public byte   Interval;
        }

        /// <summary>
        /// Lấy USB_INTERFACE_DESCRIPTOR của một alternate setting.
        /// AlternateInterfaceNumber = 0 cho hầu hết bàn phím.
        /// </summary>
        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_QueryInterfaceSettings(
            IntPtr                      InterfaceHandle,
            byte                        AlternateInterfaceNumber,
            ref USB_INTERFACE_DESCRIPTOR UsbAltInterfaceDescriptor);

        /// <summary>
        /// Lấy WINUSB_PIPE_INFORMATION của pipe theo index (0-based).
        /// </summary>
        [DllImport("winusb.dll", SetLastError = true)]
        public static extern bool WinUsb_QueryPipe(
            IntPtr                      InterfaceHandle,
            byte                        AlternateInterfaceNumber,
            byte                        PipeIndex,
            ref WINUSB_PIPE_INFORMATION PipeInformation);
    }
}
