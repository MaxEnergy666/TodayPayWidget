using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace TodayPay
{
    // One ordinary, user-visible shortcut in this account's Windows Startup folder.
    // The shortcut itself is the source of the setting, including external removal.
    internal static class SignIn
    {
        internal static string Folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        internal static string Installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "TodayPayWidget", "实时工资.exe");
        static string Running { get { return Assembly.GetExecutingAssembly().Location; } }
        internal static string LinkPath
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Folder) || !Path.IsPathRooted(Folder)) throw new DirectoryNotFoundException();
                return Path.Combine(Folder,"实时工资.lnk");
            }
        }

        static bool Same(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a) && string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
        }

        static void WithLink(bool create)
        {
            object shell = null, shortcut = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut = ((dynamic)shell).CreateShortcut(LinkPath);
                dynamic link = shortcut;
                if (create)
                {
                    string exe = File.Exists(Installed) ? Installed : Running;
                    link.TargetPath = exe;
                    link.Arguments = "--startup";
                    link.WorkingDirectory = Path.GetDirectoryName(exe);
                    link.Description = "登录 Windows 后在右下角显示迷你工资悬浮窗";
                    link.WindowStyle = 1;
                    link.Save();
                }
                else
                {
                    string target = link.TargetPath;
                    string args = link.Arguments;
                    if ((!Same(target,Installed) && !Same(target,Running)) || args != "--startup")
                        throw new IOException("启动文件夹中已有其他同名快捷方式。");
                }
            }
            finally
            {
                if (shortcut != null) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }

        internal static bool Enabled()
        {
            if (!File.Exists(LinkPath)) return false;
            WithLink(false);
            return true;
        }

        internal static void SetEnabled(bool enable)
        {
            if (Enabled()==enable) return;
            if (enable)
            {
                Directory.CreateDirectory(Folder);
                WithLink(true);
            }
            else File.Delete(LinkPath);
            if (Enabled()!=enable) throw new IOException("启动快捷方式更新失败。");
        }
    }
}
