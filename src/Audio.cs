using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace SoundSwitcher
{
    public class AudioDevice
    {
        public string Id;
        public string Name;        // e.g. "Sound BlasterX G6"
        public string Description; // e.g. "스피커"
        public int FormFactor;     // EndpointFormFactor: 1 speakers, 3 headphones, 5 headset ...
    }

    public static class Audio
    {
        const int DEVICE_STATE_ACTIVE = 1;
        static readonly PropertyKey PKEY_DeviceDesc = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        static readonly PropertyKey PKEY_FriendlyName = new PropertyKey("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        static readonly PropertyKey PKEY_InterfaceName = new PropertyKey("026e516e-b814-414b-83cd-856d6fef4822", 2);
        static readonly PropertyKey PKEY_FormFactor = new PropertyKey("1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0);

        static IMMDeviceEnumerator enumerator;
        public static IMMDeviceEnumerator Enumerator
        {
            get
            {
                if (enumerator == null) enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                return enumerator;
            }
        }

        public static List<AudioDevice> GetOutputDevices()
        {
            List<AudioDevice> list = new List<AudioDevice>();
            IMMDeviceCollection col;
            if (Enumerator.EnumAudioEndpoints(EDataFlow.Render, DEVICE_STATE_ACTIVE, out col) != 0) return list;
            int count;
            col.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IMMDevice dev;
                if (col.Item(i, out dev) != 0) continue;
                AudioDevice d = new AudioDevice();
                dev.GetId(out d.Id);
                IPropertyStore store;
                if (dev.OpenPropertyStore(0, out store) == 0)
                {
                    string iface = GetString(store, PKEY_InterfaceName);
                    string desc = GetString(store, PKEY_DeviceDesc);
                    string friendly = GetString(store, PKEY_FriendlyName);
                    d.Name = Clean(string.IsNullOrEmpty(iface) ? friendly : iface);
                    d.Description = desc ?? "";
                    d.FormFactor = GetUInt(store, PKEY_FormFactor);
                    Marshal.ReleaseComObject(store);
                }
                if (string.IsNullOrEmpty(d.Name)) d.Name = d.Id;
                Marshal.ReleaseComObject(dev);
                list.Add(d);
            }
            Marshal.ReleaseComObject(col);
            return list;
        }

        // "2- Sound BlasterX G6" -> "Sound BlasterX G6"
        static string Clean(string s)
        {
            if (s == null) return null;
            return Regex.Replace(s, @"^\d+\s*-\s*", "").Trim();
        }

        public static string GetDefaultId()
        {
            IMMDevice dev;
            if (Enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out dev) != 0 || dev == null) return null;
            string id;
            dev.GetId(out id);
            Marshal.ReleaseComObject(dev);
            return id;
        }

        public static void SetDefault(string id)
        {
            IPolicyConfig pc = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                foreach (ERole role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
                {
                    int hr = pc.SetDefaultEndpoint(id, role);
                    if (hr != 0) throw new COMException("기본 장치 변경 실패", hr);
                }
            }
            finally { Marshal.ReleaseComObject(pc); }
        }

        /// <summary>Volume/mute control of an output, or null.</summary>
        public static IAudioEndpointVolume GetVolume(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            IMMDevice dev;
            if (Enumerator.GetDevice(id, out dev) != 0 || dev == null) return null;
            try
            {
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object o;
                return dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null;
            }
            finally { Marshal.ReleaseComObject(dev); }
        }

        static string GetString(IPropertyStore store, PropertyKey key)
        {
            PropVariant v;
            if (store.GetValue(ref key, out v) != 0) return null;
            string s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null; // VT_LPWSTR
            Native.PropVariantClear(ref v);
            return s;
        }

        static int GetUInt(IPropertyStore store, PropertyKey key)
        {
            PropVariant v;
            if (store.GetValue(ref key, out v) != 0) return -1;
            int r = v.vt == 19 ? (int)(v.p.ToInt64() & 0xFFFFFFFF) : -1; // VT_UI4
            Native.PropVariantClear(ref v);
            return r;
        }
    }

    // Volume or mute of the watched output changed (also by volume keys / the Windows mixer).
    [ComVisible(true)]
    public class VolumeWatcher : IAudioEndpointVolumeCallback
    {
        public event Action Changed;
        public int OnNotify(IntPtr notifyData) { Action a = Changed; if (a != null) a(); return 0; }
    }

    // Receives Core Audio change notifications (default device / plug / unplug).
    [ComVisible(true)]
    public class AudioNotifier : IMMNotificationClient
    {
        public event Action Changed;
        void Fire() { Action a = Changed; if (a != null) a(); }
        public void OnDeviceStateChanged(string deviceId, int newState) { Fire(); }
        public void OnDeviceAdded(string deviceId) { Fire(); }
        public void OnDeviceRemoved(string deviceId) { Fire(); }
        public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string defaultDeviceId)
        {
            if (flow == EDataFlow.Render && role == ERole.Multimedia) Fire();
        }
        public void OnPropertyValueChanged(string deviceId, PropertyKey key) { }
    }
}
