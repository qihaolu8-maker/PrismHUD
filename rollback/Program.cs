using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("PrismHUD Offline Rollback")]
[assembly: AssemblyVersion("3.14.0.0")]

namespace PrismRecovery
{
    public static class Bundle
    {
        const string Title = "棱镜 · 离线回退 3.14.0 → 3.13.0";
        static byte[] Embedded(string name)
        {
            using (var stream = typeof(Bundle).Assembly.GetManifestResourceStream(name))
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
        public static byte[][] Files() { return Restore.Names.Select(Embedded).ToArray(); }
        public static string Manifest() { return Encoding.ASCII.GetString(Embedded("fingerprints")); }

        static bool Busy()
        {
            var games = Process.GetProcessesByName("SlayTheSpire2");
            foreach (var game in games) game.Dispose();
            return games.Length != 0;
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            try
            {
                if (Busy()) throw new InvalidOperationException("请先正常退出游戏，再启动回退工具。");
                using (var picker = new OpenFileDialog())
                {
                    picker.Title = "选择游戏目录内的 SlayTheSpire2.exe（不会启动游戏）";
                    picker.Filter = "Slay the Spire 2|SlayTheSpire2.exe";
                    picker.DereferenceLinks = false;
                    if (picker.ShowDialog() != DialogResult.OK) return;
                    string location = Path.Combine(Path.GetDirectoryName(picker.FileName),"mods","PrismHUD");
                    if (MessageBox.Show("备份当前模组并恢复 3.13.0？\n\n" + location +
                        "\n\n仅替换棱镜的 3 个文件。不改设置或存档。", Title, MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    var checks = Manifest().Split('\n');
                    string backup = Restore.Apply(picker.FileName, checks[0], checks[1], Files(), Busy);
                    MessageBox.Show(backup == null ? "已经是 3.13.0，未更改文件。" :
                        "已恢复并核验 3.13.0。\n\n原模组备份：\n"+backup, Title);
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
