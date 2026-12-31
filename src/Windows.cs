using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Linq;
using Windows.Storage;
using Windows.System.UserProfile;

namespace DailyBing
{
    internal static class WindowsSettings
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "DailyBing";
        internal static readonly string Command = "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --startup";

        public static bool AutoStart
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && String.Equals(key.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(Name, Command, RegistryValueKind.String);
                    else key.DeleteValue(Name, false);
                }
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SystemParametersInfo(uint action, uint param, string file, uint flags);

        public static void SetDesktop(string file)
        {
            if (!SystemParametersInfo(20, 0, file, 3))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        // Windows ships split WinMD files, while the Framework extensions reference
        // the combined SDK contract. Bind that pair of adapters at runtime.
        internal static Task AsTask(object operation, Type result)
        {
            string signature = result == null ? "IAsyncAction" : "IAsyncOperation`1";
            var adapter = typeof(WindowsRuntimeSystemExtensions).GetMethods()
                .Single(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.Name == signature);
            if (result != null) adapter = adapter.MakeGenericMethod(result);
            return (Task)adapter.Invoke(null, new[] { operation });
        }

        public static async Task<StorageFile> OpenImage(string file)
        {
            return await (Task<StorageFile>)AsTask(StorageFile.GetFileFromPathAsync(file), typeof(StorageFile));
        }

        public static async Task SetLockScreen(string file)
        {
            StorageFile image = await OpenImage(file);
            await AsTask(LockScreen.SetImageFileAsync(image), null);
        }
    }
}
