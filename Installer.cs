using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Installer
{
    private sealed class Change
    {
        internal string Target;
        internal string Before;
        internal string After;
        internal bool Existed;
        internal bool Remove;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length > 2 || (args.Length > 0 && args[0] != "install" && args[0] != "restore"))
                throw new ArgumentException("用法：JuiceChinesePatch.exe [install|restore] [游戏文件夹]");
            bool restore = args.Length > 0 && args[0] == "restore";
            string root = args.Length == 2 ? args[1] : SelectGame();
            if (root == null) return 0;
            root = Path.GetFullPath(root);
            if (!File.Exists(Path.Combine(root, "Juice Galaxy.exe")))
                throw new InvalidOperationException("请选择包含 Juice Galaxy.exe 的游戏文件夹。");
            foreach (Process process in Process.GetProcessesByName("Juice Galaxy"))
                using (process)
                    throw new InvalidOperationException("请先退出游戏，再运行补丁。");
            string lockPath = Path.Combine(root, ".juice-chinese.lock");
            using (var gameLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.None, 4096, FileOptions.DeleteOnClose))
                Run(root, restore, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "payload"));
            Console.WriteLine(restore ? "已还原英文原版。" : "汉化已安装。现在可以启动游戏。");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static string SelectGame()
    {
        if (File.Exists(Path.Combine(Environment.CurrentDirectory, "Juice Galaxy.exe")))
            return Environment.CurrentDirectory;
        using (var dialog = new OpenFileDialog())
        {
            dialog.Title = "请选择 Juice Galaxy.exe";
            dialog.FileName = "Juice Galaxy.exe";
            dialog.Filter = "Juice Galaxy (Juice Galaxy.exe)|Juice Galaxy.exe";
            return dialog.ShowDialog() == DialogResult.OK ? Path.GetDirectoryName(dialog.FileName) : null;
        }
    }

    private static void Run(string root, bool restore, string payload)
    {
        List<Payload> entries = Payload.ReadManifest(Path.Combine(payload, "manifest.tsv"));
        string stage = Path.Combine(root, ".juice-chinese-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var pending = new List<Change>();
        var applied = new List<Change>();
        bool preserveStage = false;
        try
        {
            foreach (Payload entry in entries)
            {
                string destination = Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar));
                bool exists = File.Exists(destination);
                string actual = exists ? Payload.Hash(destination) : "-";
                string desired = restore ? entry.Stock : entry.Chinese;
                if (actual == desired) continue;
                bool upgrading = actual == entry.Previous;
                if (!upgrading && actual != (restore ? entry.Chinese : entry.Stock))
                    throw new InvalidDataException("文件与补丁支持的 Windows v0.3.0 版本不符：" + entry.Path);

                string after = Path.Combine(stage, entry.Id + ".after");
                bool remove = desired == "-";
                if (!remove)
                {
                    if (entry.Stock == "-")
                        File.Copy(Path.Combine(payload, entry.Id + ".new"), after);
                    else
                    {
                        byte[] source = File.ReadAllBytes(destination);
                        if (upgrading)
                            source = Delta.Apply(source, File.ReadAllBytes(Path.Combine(payload, entry.Id + ".upgrade")));
                        if (!upgrading || restore)
                        {
                            string suffix = restore ? ".restore" : ".install";
                            source = Delta.Apply(source, File.ReadAllBytes(Path.Combine(payload, entry.Id + suffix)));
                        }
                        File.WriteAllBytes(after, source);
                    }
                    if (Payload.Hash(after) != desired)
                        throw new InvalidDataException("补丁校验失败：" + entry.Path);
                }
                pending.Add(new Change { Target = destination, Before = Path.Combine(stage, entry.Id + ".before"),
                    After = after, Existed = exists, Remove = remove });
            }

            foreach (Change change in pending)
            {
                if (change.Remove)
                    File.Move(change.Target, change.Before);
                else if (change.Existed)
                    File.Replace(change.After, change.Target, change.Before);
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(change.Target));
                    File.Move(change.After, change.Target);
                }
                applied.Add(change);
            }
        }
        catch
        {
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                Change change = applied[i];
                try
                {
                    if (change.Remove) File.Move(change.Before, change.Target);
                    else if (change.Existed) File.Replace(change.Before, change.Target, null);
                    else File.Delete(change.Target);
                }
                catch (IOException) { preserveStage = true; }
                catch (UnauthorizedAccessException) { preserveStage = true; }
            }
            if (preserveStage) Console.Error.WriteLine("部分文件暂存于 " + stage);
            throw;
        }
        finally
        {
            if (!preserveStage)
            {
                foreach (string file in Directory.GetFiles(stage)) File.Delete(file);
                Directory.Delete(stage);
            }
        }
    }
}
