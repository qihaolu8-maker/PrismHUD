using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace PrismRecovery
{
    // The standalone utility only knows these three files. Both deployments
    // must match the corresponding release bytes, not just a manifest version.
    public static class Restore
    {
        public static readonly string[] Names = { "PrismHUD.dll", "PrismHUD.json", "prism.png" };

        public static string Digest(byte[][] files)
        {
            if (files.Length != Names.Length) throw new InvalidDataException("文件数量不匹配");
            using (var sha = SHA256.Create())
                return string.Join(":", files.Select(bytes => BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "")));
        }

        static void VerifyPath(string path)
        {
            if (!Path.IsPathRooted(path) || Path.GetFullPath(path) != path || path.StartsWith(@"\\") ||
                path.IndexOf(':', 2) >= 0) throw new IOException("请选择本地游戏目录");
            for (string p = path; p != null; p = Path.GetDirectoryName(p))
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("路径含链接或重定向，已取消");
        }

        static string Read(string folder)
        {
            VerifyPath(folder);
            var entries = Directory.GetFileSystemEntries(folder);
            if (entries.Length != 3 || entries.Any(f => !Names.Contains(Path.GetFileName(f))))
                throw new IOException("模组目录包含额外或缺失的文件，不会覆盖。");
            foreach (var file in entries)
            {
                VerifyPath(file);
                if (!File.Exists(file) || new FileInfo(file).Length > 16777216)
                    throw new IOException("文件类型或大小不符");
            }
            return Digest(Names.Select(name => File.ReadAllBytes(Path.Combine(folder, name))).ToArray());
        }

        static void CheckClosed(Func<bool> busy)
        {
            if (busy()) throw new InvalidOperationException("请完全退出游戏后重试。");
        }

        // Move only the selected game's exact mod directory or one of the
        // two fresh siblings under its recovery folder. Never merge folders.
        static void Swap(string from, string to, string target, string backupRoot)
        {
            VerifyPath(from);
            VerifyPath(Path.GetDirectoryName(to));
            foreach (var path in new[] { from, to })
                if (path != target && Path.GetDirectoryName(path) != backupRoot)
                    throw new IOException("无效的目标目录");
            if (Directory.Exists(to) || File.Exists(to)) throw new IOException("目标位置已被占用");
            Directory.Move(from, to);
        }

        public static string Apply(string executable, string installed, string previous, byte[][] payload, Func<bool> busy)
        {
            CheckClosed(busy);
            VerifyPath(executable);
            if (!File.Exists(executable) || !string.Equals(Path.GetFileName(executable),"SlayTheSpire2.exe",StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择 SlayTheSpire2.exe");
            if (installed == previous || Digest(payload) != previous) throw new InvalidDataException("回退包损坏或版本不符");
            string game = Path.GetDirectoryName(executable);
            string target = Path.Combine(game, "mods", "PrismHUD");
            string current = Read(target);
            if (current == previous) return null;
            if (current != installed) throw new InvalidDataException("仅支持原版发布包 v3.14.0，未覆盖现有模组。");
            string stash = Path.Combine(game, "PrismHUD-backups");
            Directory.CreateDirectory(stash);
            VerifyPath(stash);
            string root = Path.Combine(stash, Guid.NewGuid().ToString("N"));
            if (Directory.Exists(root)) throw new IOException("备份目录已存在");
            Directory.CreateDirectory(root);
            VerifyPath(root);
            string stage = Path.Combine(root, "pending");
            string backup = Path.Combine(root, "previous-3.14.0");
            Directory.CreateDirectory(stage);
            VerifyPath(stage);
            for (int i=0; i<Names.Length; ++i)
                using (var f = new FileStream(Path.Combine(stage, Names[i]), FileMode.CreateNew, FileAccess.Write))
                    f.Write(payload[i], 0, payload[i].Length);
            if (Read(stage) != previous || Read(target) != installed) throw new IOException("准备期间文件变化，已取消");
            CheckClosed(busy);
            Swap(target, backup, target, root);
            bool placed = false;
            try
            {
                if (Read(backup) != installed) throw new IOException("备份内容不匹配");
                CheckClosed(busy);
                Swap(stage, target, target, root);
                placed = true;
                if (Read(target) != previous) throw new IOException("回退后文件核验失败");
                return backup;
            }
            catch (Exception cause)
            {
                try
                {
                    if (placed) Swap(target, stage, target, root);
                    Swap(backup, target, target, root);
                    if (Read(target) != installed) throw new IOException("原文件校验失败");
                }
                catch (Exception failure)
                {
                    throw new IOException("请勿启动游戏，请核对备份和模组目录：\n" + root + "\n" + failure.Message, cause);
                }
                throw;
            }
        }
    }
}
