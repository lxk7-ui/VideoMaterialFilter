using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Bxe 视频素材筛选")]
[assembly: AssemblyProduct("Bxe")]
[assembly: AssemblyDescription("自动筛掉带抖音号、写了价格、说了价格的视频素材")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace SucaiShaixuan
{
    public class App
    {
        private static Mutex _single;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int cmd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [STAThread]
        public static void Main()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            Theme.Apply(AppState.Load().Theme);
            // Two windows would move the same files at the same time; bring the open one forward instead.
            // Same mutex name as 素材筛选器 v2.x, so an old version and Bxe never run side by side either.
            bool created;
            _single = new Mutex(true, "SucaiShaixuan.SingleInstance", out created);
            if (!created)
            {
                IntPtr h = FindWindow(null, AppInfo.Name + " " + AppInfo.Version);
                if (h != IntPtr.Zero)
                {
                    ShowWindow(h, 9);
                    SetForegroundWindow(h);
                }
                else
                {
                    Dialog.Show(null, AppInfo.Name + "（或旧版「" + AppInfo.OldName + "」）已经开着了，在任务栏里找一下它的窗口。", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }
            app.DispatcherUnhandledException += (s, e) =>
            {
                Paths.AppendLog(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  界面出错：" + e.Exception);
                e.Handled = true;
                string msg = "出错了：" + e.Exception.Message + "\n\n详细信息已写进「运行日志.txt」。";
                try
                {
                    Dialog.Show(app.MainWindow, msg, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                catch
                {
                    MessageBox.Show(msg, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            app.Run(new MainWindow());
            GC.KeepAlive(_single);
        }
    }
}
