// Taskbar identity. The process is powershell.exe, so without an explicit
// AppUserModelID Windows groups our window under PowerShell and shows its icon.
// The same ID is stamped on the Start-menu shortcut by the installer.
using System;
using System.Runtime.InteropServices;

namespace SoundSwitcher
{
    public static class Shell
    {
        public const string AppId = "SoundSwitcher.App";
        const string AumidFmt = "9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3";

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IPropertyStore store);

        public static void SetProcessAppId()
        {
            try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { }
        }

        /// <summary>Taskbar button of this window: our ID, icon, and how to relaunch when pinned.</summary>
        public static void SetWindowIdentity(IntPtr hwnd, string relaunchCommand, string iconPath)
        {
            try
            {
                Guid iid = typeof(IPropertyStore).GUID;
                IPropertyStore store;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out store) != 0 || store == null) return;
                try
                {
                    SetString(store, 5, AppId);                           // System.AppUserModel.ID
                    SetString(store, 2, relaunchCommand);                 // RelaunchCommand
                    SetString(store, 3, iconPath);                        // RelaunchIconResource
                    SetString(store, 4, "Sound Switcher");                // RelaunchDisplayNameResource
                    store.Commit();
                }
                finally { Marshal.ReleaseComObject(store); }
            }
            catch (Exception ex) { App.Log(ex); }
        }

        public static void SetString(IPropertyStore store, int pid, string value)
        {
            PropertyKey key = new PropertyKey(AumidFmt, pid);
            PropVariant v = new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(value) }; // VT_LPWSTR
            try { store.SetValue(ref key, ref v); }
            finally { Native.PropVariantClear(ref v); }
        }
    }
}
