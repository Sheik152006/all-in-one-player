// Installs for the current user only. No admin rights, and no default apps are changed.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;

namespace AioPlayer
{
    public static class Installer
    {
        public const string AppName = "All-in-One Player"; const string ExeName = "All-in-One Player.exe";
#if TEST   // the test program installs into its own folder and registry names
        const string RegKey = @"Software\AioPlayerTest\Uninstall", OpenKey = @"Software\AioPlayerTest\Open"; public static string Root = "";
        static string Local { get { return Root; } } static string Docs { get { return Path.Combine(Root, "Documents"); } }
        static string[] Shortcuts { get { return new[] { Path.Combine(Root, "start.lnk"), Path.Combine(Root, "desktop.lnk") }; } }
#else
        const string RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AllInOnePlayer", OpenKey = @"Software\Classes\Applications\" + ExeName;
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } } static string Docs { get { return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } }
        static string[] Shortcuts { get { return new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk") }; } }
#endif
        static readonly string[] Files = { ExeName, "libmpv-2.dll", "Licences.txt", "PhotoEdit.dll", "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll", "WebView2Loader.dll" };
        // The Edit-Photo command: PowerShell finds it here by itself, without a change to its safety policy.
        static string Module { get { return Path.Combine(Docs, "WindowsPowerShell", "Modules", "PhotoEdit"); } }
        static string Dir { get { return Path.Combine(Local, "Programs", AppName); } }
        static string Exe { get { return Path.Combine(Dir, ExeName); } }
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);

        public static int Run(bool install, bool quiet)
        {
            try
            {
                if (!install && !quiet && MessageBox.Show("Remove All-in-One Player from this PC?\n\nIts settings, playback history, saved thumbnails and YouTube sign-in are removed too. Your photos, videos, music, screenshots, recorded mixes and playlists stay.", AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return 0;
                if (install) Install(); else Uninstall(); if (!quiet) MessageBox.Show(install ? "All-in-One Player is installed. Open it from the Start menu or the desktop." : "All-in-One Player was removed.", AppName); return 0;
            }
            catch (FileNotFoundException ex) { if (quiet) return 1; MessageBox.Show("A file of the player is missing, so this did not finish.\n\n" + ex.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
            catch (IOException) { if (quiet) return 2; MessageBox.Show("Close All-in-One Player first, then try again.", AppName); return 2; }
            catch (Exception ex) { if (quiet) return 1; MessageBox.Show("This did not finish.\n\n" + ex.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
        }
        static void Install()
        {
            var from = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); Directory.CreateDirectory(Dir);
            if (!string.Equals(from, Dir, StringComparison.OrdinalIgnoreCase)) foreach (var f in Files) File.Copy(Path.Combine(from, f), Path.Combine(Dir, f), true);
            // A PowerShell window that is using the command keeps its old copy until it is closed.
            Directory.CreateDirectory(Module); foreach (var o in Directory.GetFiles(Module, "PhotoEdit*.old")) try { File.Delete(o); } catch { } var to = Path.Combine(Module, "PhotoEdit.dll");
            if (File.Exists(to)) try { File.Delete(to); } catch { File.Move(to, Path.Combine(Module, "PhotoEdit " + DateTime.Now.ToString("HHmmss") + ".old")); } File.Copy(Path.Combine(Dir, "PhotoEdit.dll"), to);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (var p in Shortcuts) { dynamic s = shell.CreateShortcut(p); s.TargetPath = Exe; s.WorkingDirectory = Dir; s.Description = "Play videos and music and view photos"; s.Save(); }
            using (var k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                k.SetValue("DisplayName", AppName); k.SetValue("DisplayVersion", "1.0"); k.SetValue("Publisher", "Built on this PC"); k.SetValue("DisplayIcon", Exe); k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall"); k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --quiet");
                k.SetValue("EstimatedSize", (int)(Files.Sum(f => new FileInfo(Path.Combine(Dir, f)).Length) / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            // Lists the app under "Open with". The current default apps stay as they are.
            using (var k = Registry.CurrentUser.CreateSubKey(OpenKey))
            {
                k.SetValue("FriendlyAppName", AppName); using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", "\"" + Exe + "\" \"%1\""); using (var t = k.CreateSubKey("SupportedTypes")) foreach (var e in Media.Photo.Concat(Media.Video).Concat(Media.Audio)) t.SetValue(e, "");
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        static void Uninstall()
        {
            // Fails with a clear message while the app is open, before anything is removed.
#if !TEST
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName))) if (p.Id != Process.GetCurrentProcess().Id) throw new IOException();
#endif
            foreach (var p in Shortcuts) if (File.Exists(p)) File.Delete(p); Registry.CurrentUser.DeleteSubKeyTree(RegKey, false); Registry.CurrentUser.DeleteSubKeyTree(OpenKey, false);
            var data = Path.Combine(Local, AppName); if (Directory.Exists(data)) foreach (var f in new[] { "settings.json", "history.json", "log.txt", "settings.json.bad", "history.json.bad", "startup.jit", "music.json", "music.json.bad", "music.db", "music.db.bad", "dj.json", "radio.json", "radio.json.bad" }) File.Delete(Path.Combine(data, f));
            foreach (var x in new[] { "luts", "lutcache" }) { var ld = Path.Combine(data, x); if (Directory.Exists(ld)) { foreach (var f in Directory.GetFiles(ld, "*.cube*")) File.Delete(f); if (!Directory.EnumerateFileSystemEntries(ld).Any()) Directory.Delete(ld); } } foreach (var x in new[] { "tv\\logos|*.png", "tv|*.m3u", "djtemp|*.pcm" }) { var q = x.Split('|'); var td = Path.Combine(data, q[0]); if (Directory.Exists(td)) { foreach (var f in Directory.GetFiles(td, q[1])) File.Delete(f); if (!Directory.EnumerateFileSystemEntries(td).Any()) Directory.Delete(td); } } var yt = Path.Combine(data, "youtube"); if (Directory.Exists(yt)) try { Directory.Delete(yt, true); } catch { }
            var th = Path.Combine(data, "thumbs"); if (Directory.Exists(th)) { foreach (var f in Directory.GetFiles(th, "*.jpg*").Concat(Directory.GetFiles(th, "*.scenes*"))) File.Delete(f); if (!Directory.EnumerateFileSystemEntries(th).Any()) Directory.Delete(th); } if (Directory.Exists(data) && !Directory.EnumerateFileSystemEntries(data).Any()) Directory.Delete(data);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); var olds = Directory.Exists(Dir) ? Directory.GetFiles(Dir, AppName + "*.old") : new string[0]; if (Directory.Exists(Module)) { foreach (var f in Directory.GetFiles(Module, "PhotoEdit*")) try { File.Delete(f); } catch { } if (!Directory.EnumerateFileSystemEntries(Module).Any()) Directory.Delete(Module); }
            var cmd = "/c ping -n 3 127.0.0.1 >nul & " + string.Join(" & ", Files.Select(f => Path.Combine(Dir, f)).Concat(olds).Select(f => "del \"" + f + "\"")) + " & rmdir \"" + Dir + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", cmd) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }
    }
}
