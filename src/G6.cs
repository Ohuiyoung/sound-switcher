// Sound BlasterX G6 front (headphones) / rear (speakers) output switch.
// The G6 exposes a single Windows endpoint; the jack is chosen by vendor HID
// reports on USB interface 4, the same reports Sound Blaster Command sends.
// Report sequence from github.com/nils-skowasch/soundblaster-x-g6-cli (payloads/).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace SoundSwitcher
{
    public static class G6
    {
        static readonly object gate = new object();

        public static bool IsG6(AudioDevice d)
        {
            string n = (d.Name ?? "").ToLowerInvariant();
            return n.Contains("blaster") && n.Contains("g6");
        }

        static List<byte[]> Payload(bool headphones)
        {
            List<byte[]> p = new List<byte[]>();
            p.Add(new byte[] { 0x5a, 0x2c, 0x05, 0x00, (byte)(headphones ? 0x04 : 0x02) });
            p.Add(new byte[] { 0x5a, 0x2c, 0x01, 0x01 });
            List<byte> tail = new List<byte>();
            for (byte b = 0x0a; b <= 0x14; b++) tail.Add(b);
            if (headphones) tail.AddRange(new byte[] { 0x09, 0x06, 0x09 });
            else tail.AddRange(new byte[] { 0x09, 0x09 });
            foreach (byte x in tail)
            {
                p.Add(new byte[] { 0x5a, 0x12, 0x07, 0x01, 0x96, x });
                p.Add(new byte[] { 0x5a, 0x11, 0x03, 0x01, 0x96, x });
            }
            return p;
        }

        /// <summary>Sends the output switch. Returns null on success, else an error message.</summary>
        public static string SetOutput(bool headphones)
        {
            lock (gate)
            {
                int reportLen;
                using (SafeFileHandle h = Open(out reportLen))
                {
                    if (h == null) return "G6 제어 장치(HID)를 찾을 수 없습니다";
                    foreach (byte[] data in Payload(headphones))
                    {
                        byte[] buf = new byte[reportLen];      // buf[0] = report id 0
                        Array.Copy(data, 0, buf, 1, Math.Min(data.Length, reportLen - 1));
                        int written;
                        if (!Native.WriteFile(h, buf, buf.Length, out written, IntPtr.Zero))
                            return "G6 명령 전송 실패 (오류 " + Marshal.GetLastWin32Error() + ")";
                        Thread.Sleep(2);
                    }
                }
                return null;
            }
        }

        static SafeFileHandle Open(out int reportLen)
        {
            reportLen = 0;
            Guid hid;
            Native.HidD_GetHidGuid(out hid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, 0x02 | 0x10); // PRESENT | DEVICEINTERFACE
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return null;
            try
            {
                for (int i = 0; ; i++)
                {
                    SP_DEVICE_INTERFACE_DATA did = new SP_DEVICE_INTERFACE_DATA();
                    did.cbSize = Marshal.SizeOf(did);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref did)) break;
                    string path = DevicePath(set, did);
                    if (path == null) continue;
                    string lp = path.ToLowerInvariant();
                    if (!lp.Contains("vid_041e&pid_3256") || !lp.Contains("&mi_04")) continue;

                    SafeFileHandle h = Native.CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h.IsInvalid) h = Native.CreateFile(path, 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h.IsInvalid) continue;
                    IntPtr pre;
                    if (Native.HidD_GetPreparsedData(h, out pre))
                    {
                        HIDP_CAPS caps;
                        Native.HidP_GetCaps(pre, out caps);
                        Native.HidD_FreePreparsedData(pre);
                        if (caps.OutputReportByteLength >= 65) { reportLen = caps.OutputReportByteLength; return h; }
                    }
                    h.Dispose();
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return null;
        }

        static string DevicePath(IntPtr set, SP_DEVICE_INTERFACE_DATA did)
        {
            int size;
            Native.SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out size, IntPtr.Zero);
            if (size <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref did, buf, size, out size, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
    }
}
