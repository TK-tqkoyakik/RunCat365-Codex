using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace RunCatCodexInstaller;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new InstallerForm());
    }
}

internal sealed class InstallerForm : Form
{
    private const string AppFileName = "RunCat 365.exe";
    private const string InstalledProductName = "RunCat-Codex";
    private const string StartupValueName = "RunCat-Codex";
    private const string HookFileName = "runcat-codex-hook.ps1";
    private const string RestartFileName = "Restart-RunCat-Codex.vbs";

    private readonly string sourceRoot = AppContext.BaseDirectory;
    private readonly string installRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        InstalledProductName);
    private readonly CheckBox startWithWindowsCheckBox;
    private readonly Label statusLabel;
    private readonly Button installButton;

    internal InstallerForm()
    {
        Text = "RunCat-Codex セットアップ";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(700, 610);
        BackColor = Color.White;

        var title = new Label
        {
            AutoSize = false,
            Location = new Point(32, 24),
            Size = new Size(630, 48),
            Text = "RunCat-Codex をかんたんインストール",
            Font = new Font("Yu Gothic UI", 20, FontStyle.Bold),
            ForeColor = Color.FromArgb(35, 35, 35)
        };

        var intro = new Label
        {
            AutoSize = false,
            Location = new Point(36, 82),
            Size = new Size(620, 54),
            Text = "猫がタスクバーで走りながら、Codex の利用量を教えてくれます。\nむずかしい設定は、ほとんど自動で行います。",
            Font = new Font("Yu Gothic UI", 11),
            ForeColor = Color.FromArgb(70, 70, 70)
        };

        var steps = new GroupBox
        {
            Text = "やることは3つだけ",
            Location = new Point(32, 150),
            Size = new Size(630, 176),
            Font = new Font("Yu Gothic UI", 11, FontStyle.Bold)
        };
        steps.Controls.Add(CreateStepLabel("1", "Codexをインストールしておく", 22));
        steps.Controls.Add(CreateStepLabel("2", "下の「インストールする」を押す", 68));
        steps.Controls.Add(CreateStepLabel("3", "猫をクリックして利用量を見る", 114));

        startWithWindowsCheckBox = new CheckBox
        {
            AutoSize = true,
            Location = new Point(40, 344),
            Text = "Windowsを起動したときも猫を表示する（おすすめ）",
            Checked = true,
            Font = new Font("Yu Gothic UI", 10)
        };

        installButton = new Button
        {
            Location = new Point(40, 382),
            Size = new Size(270, 52),
            Text = "インストールする",
            Font = new Font("Yu Gothic UI", 13, FontStyle.Bold),
            BackColor = Color.FromArgb(35, 125, 85),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        installButton.Click += (_, _) => Install();

        statusLabel = new Label
        {
            AutoSize = false,
            Location = new Point(332, 382),
            Size = new Size(320, 52),
            Text = "準備OKです。ボタンを押してください。",
            Font = new Font("Yu Gothic UI", 10),
            ForeColor = Color.FromArgb(70, 70, 70)
        };

        var credit = new GroupBox
        {
            Text = "元になったRunCatと作者",
            Location = new Point(32, 458),
            Size = new Size(630, 120),
            Font = new Font("Yu Gothic UI", 10, FontStyle.Bold)
        };
        credit.Controls.Add(CreateLink("元のWindows版：RunCat 365（runcat-dev）", "https://github.com/runcat-dev/RunCat365", 22));
        credit.Controls.Add(CreateLink("Mac版：RunCat Neo（runcat-dev）", "https://github.com/runcat-dev/RunCatNeo", 50));
        credit.Controls.Add(CreateLink("作者：Takuto NAKAMURA（Kyome / Kyome22）", "https://github.com/Kyome22/menubar_runcat", 78));

        Controls.AddRange([title, intro, steps, startWithWindowsCheckBox, installButton, statusLabel, credit]);
    }

    private static Label CreateStepLabel(string number, string text, int top)
    {
        return new Label
        {
            AutoSize = false,
            Location = new Point(24, top),
            Size = new Size(560, 38),
            Text = $"  {number}   {text}",
            Font = new Font("Yu Gothic UI", 11),
            ForeColor = Color.FromArgb(45, 45, 45)
        };
    }

    private static LinkLabel CreateLink(string text, string url, int top)
    {
        var link = new LinkLabel
        {
            AutoSize = true,
            Location = new Point(22, top),
            Text = text,
            Font = new Font("Yu Gothic UI", 9),
            LinkColor = Color.FromArgb(30, 90, 170)
        };
        link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        return link;
    }

    private void Install()
    {
        installButton.Enabled = false;
        try
        {
            var sourceApp = Path.Combine(sourceRoot, AppFileName);
            if (!File.Exists(sourceApp))
            {
                throw new FileNotFoundException($"{AppFileName} がセットアップファイルの近くにありません。", sourceApp);
            }

            StopRunCatProcesses();
            Directory.CreateDirectory(installRoot);
            File.Copy(sourceApp, Path.Combine(installRoot, AppFileName), true);

            CopyRequiredFile(HookFileName);
            CopyRequiredFile(RestartFileName);
            ConfigureCodexHook();
            CreateShortcuts();
            ConfigureStartup();

            statusLabel.Text = "インストールできました。猫を起動しています。";
            Process.Start(new ProcessStartInfo(Path.Combine(installRoot, AppFileName))
            {
                WorkingDirectory = installRoot,
                UseShellExecute = true
            });
            MessageBox.Show(
                "できました！\n\nタスクバーの猫をクリックすると、Codexの利用量が見られます。\n見えなくなったときは、デスクトップの「RunCat-Codex 再起動」を押してください。",
                "インストール完了",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            statusLabel.Text = "インストールできませんでした。";
            MessageBox.Show(
                exception.Message,
                "セットアップで困ったとき",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            installButton.Enabled = true;
        }
    }

    private void CopyRequiredFile(string fileName)
    {
        var source = Path.Combine(sourceRoot, fileName);
        if (!File.Exists(source)) throw new FileNotFoundException($"{fileName} がありません。", source);
        File.Copy(source, Path.Combine(installRoot, fileName), true);
    }

    private void ConfigureCodexHook()
    {
        var codexRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        Directory.CreateDirectory(codexRoot);
        var hookPath = Path.Combine(codexRoot, HookFileName);
        File.Copy(Path.Combine(sourceRoot, HookFileName), hookPath, true);

        var hooksPath = Path.Combine(codexRoot, "hooks.json");
        JsonObject root;
        if (File.Exists(hooksPath))
        {
            var backup = $"{hooksPath}.runcat-backup-{DateTime.Now:yyyyMMdd-HHmmss}.json";
            File.Copy(hooksPath, backup, true);
            root = JsonNode.Parse(File.ReadAllText(hooksPath)) as JsonObject ?? new JsonObject();
        }
        else
        {
            root = new JsonObject();
        }

        if (root["hooks"] is not JsonObject hooks)
        {
            hooks = new JsonObject();
            root["hooks"] = hooks;
        }
        if (hooks["Stop"] is not JsonArray stop)
        {
            stop = new JsonArray();
            hooks["Stop"] = stop;
        }

        var alreadyConfigured = stop
            .OfType<JsonObject>()
            .SelectMany(group => group["hooks"] is JsonArray groupHooks ? groupHooks : [])
            .OfType<JsonObject>()
            .Any(hook => hook["command"]?.ToString()?.Contains(HookFileName, StringComparison.OrdinalIgnoreCase) == true);

        if (!alreadyConfigured)
        {
            var command = $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{hookPath}\"";
            stop.Add(new JsonObject
            {
                ["hooks"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["type"] = "command",
                        ["command"] = command,
                        ["timeout"] = 5
                    }
                }
            });
            var json = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(hooksPath, json, new System.Text.UTF8Encoding(false));
        }
    }

    private void CreateShortcuts()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var startMenu = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            "Programs");
        Directory.CreateDirectory(startMenu);

        CreateShortcut(
            Path.Combine(desktop, "RunCat-Codex.lnk"),
            Path.Combine(installRoot, AppFileName),
            "",
            installRoot);
        CreateShortcut(
            Path.Combine(desktop, "RunCat-Codex 再起動.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wscript.exe"),
            $"//B //Nologo \"{Path.Combine(installRoot, RestartFileName)}\"",
            installRoot);
        CreateShortcut(
            Path.Combine(startMenu, "RunCat-Codex.lnk"),
            Path.Combine(installRoot, AppFileName),
            "",
            installRoot);
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string workingDirectory)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("ショートカットを作れませんでした。");
        var shell = Activator.CreateInstance(shellType) ?? throw new InvalidOperationException("ショートカットを作れませんでした。");
        var shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, [shortcutPath]);
        if (shortcut is null) throw new InvalidOperationException("ショートカットを作れませんでした。");
        var shortcutType = shortcut.GetType();
        shortcutType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, [targetPath]);
        shortcutType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, [arguments]);
        shortcutType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, [workingDirectory]);
        shortcutType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, [$"{targetPath},0"]);
        shortcutType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, ["RunCat-Codex"]);
        shortcutType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
    }

    private void ConfigureStartup()
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (key is null) return;
        if (startWithWindowsCheckBox.Checked)
        {
            key.SetValue(StartupValueName, $"\"{Path.Combine(installRoot, AppFileName)}\"");
        }
        else
        {
            key.DeleteValue(StartupValueName, false);
        }
    }

    private static void StopRunCatProcesses()
    {
        foreach (var name in new[] { "RunCat365", "RunCat 365" })
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    process.Kill(true);
                    process.WaitForExit(3000);
                }
                catch (InvalidOperationException)
                {
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
    }
}
