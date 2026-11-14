using System;
using System.Threading;
using System.Windows.Forms;

namespace PinTop
{
    internal static class Program
    {
        private const string MutexName = "Local\\PinTop_SingleInstance_Mutex_v1";
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [STAThread]
        private static void Main(string[] args)
        {
            EnablePerMonitorDpiAwareness();

            uint showPanelMsg = NativeMethods.RegisterWindowMessage("PinTop_ShowControlPanel_Msg_v1");
            bool isRelaunch = args != null && args.Length > 0 &&
                string.Equals(args[0], "--relaunch", StringComparison.OrdinalIgnoreCase);

            bool createdNew = false;
            Mutex mutex = null;

            try
            {
                int attempts = isRelaunch ? 30 : 1;
                for (int i = 0; i < attempts; i++)
                {
                    mutex = new Mutex(true, MutexName, out createdNew);
                    if (createdNew) break;

                    mutex.Dispose();
                    mutex = null;
                    if (i + 1 < attempts)
                    {
                        Thread.Sleep(100);
                    }
                }

                if (!createdNew)
                {
                    if (showPanelMsg != 0)
                    {
                        NativeMethods.PostMessage(HWND_BROADCAST, showPanelMsg, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(showPanelMsg));
            }
            finally
            {
                if (mutex != null)
                {
                    if (createdNew)
                    {
                        try { mutex.ReleaseMutex(); } catch { }
                    }
                    mutex.Dispose();
                }
            }
        }

        private static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                if (NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                {
                    return;
                }
            }
            catch
            {
                // Older Windows fallback
            }

            try
            {
                NativeMethods.SetProcessDPIAware();
            }
            catch
            {
                // Ignore
            }
        }
    }
}
