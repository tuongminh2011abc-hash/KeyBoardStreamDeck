using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Dùng SetupDiGetClassDevs với DIGCF_PRESENT để lấy danh sách instance ID
    /// của các thiết bị ĐANG THỰC SỰ CẮM vào máy (không phải ghost/lịch sử trong Registry).
    /// Registry giữ lại record cũ ngay cả khi đã rút USB ra, nên phải cross-check với API này.
    /// </summary>
    internal static class PresentDeviceScanner
    {
        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_ALLCLASSES = 0x00000004;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(
            IntPtr ClassGuid, string? Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet, uint MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInstanceId(
            IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData,
            System.Text.StringBuilder DeviceInstanceId, uint DeviceInstanceIdSize, out uint RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        /// <summary>
        /// Trả về tập hợp toàn bộ Instance ID (dạng "USB\VID_046D&amp;PID_C31C&amp;MI_00\6&amp;xxxx&amp;0&amp;0000")
        /// của các thiết bị đang thực sự cắm vào máy, không phân biệt class.
        /// So khớp (case-insensitive) với Registry key path để lọc ghost device.
        /// </summary>
        public static HashSet<string> GetPresentInstanceIds()
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            IntPtr devInfo = SetupDiGetClassDevs(
                IntPtr.Zero, null, IntPtr.Zero,
                DIGCF_PRESENT | DIGCF_ALLCLASSES);

            if (devInfo == INVALID_HANDLE_VALUE || devInfo == IntPtr.Zero)
                return result;

            try
            {
                var data = new SP_DEVINFO_DATA();
                data.cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>();

                for (uint i = 0; SetupDiEnumDeviceInfo(devInfo, i, ref data); i++)
                {
                    var sb = new System.Text.StringBuilder(512);
                    if (SetupDiGetDeviceInstanceId(devInfo, ref data, sb, (uint)sb.Capacity, out _))
                    {
                        result.Add(sb.ToString());
                    }

                    // Reset cbSize cho lần lặp kế (một số driver ghi đè)
                    data.cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>();
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }

            return result;
        }

        /// <summary>
        /// Kiểm tra 1 instance ID cụ thể (ghép từ Registry: "VID_xxxx&amp;PID_xxxx[&amp;MI_xx]\instanceId")
        /// có nằm trong danh sách thiết bị đang cắm thật không.
        /// </summary>
        public static bool IsPresent(HashSet<string> presentIds, string registryKeyLeaf, string instanceId)
        {
            // Registry lưu dạng: USB\VID_046D&PID_C31C&MI_00\6&abcd&0&0000
            string fullId = $"USB\\{registryKeyLeaf}\\{instanceId}";
            return presentIds.Contains(fullId);
        }
    }
}
