using System.Diagnostics;
using RunCat365.Properties;

namespace RunCat365
{
    internal sealed class DashboardDisplaySettings
    {
        internal DashboardDisplaySettings(
            IEnumerable<string> visibleAiProviderIds,
            bool showCpu,
            bool showSystem,
            bool showUser,
            bool showIdle,
            bool showMemory,
            bool showTemperature,
            bool showCpuGraph,
            int dashboardScale,
            bool showRefreshButton,
            bool toggleLidActionOnAcPower,
            bool toggleLidActionOnBatteryPower
        )
        {
            VisibleAiProviderIds = new HashSet<string>(visibleAiProviderIds, StringComparer.OrdinalIgnoreCase);
            ShowCpu = showCpu;
            ShowSystem = showSystem;
            ShowUser = showUser;
            ShowIdle = showIdle;
            ShowMemory = showMemory;
            ShowTemperature = showTemperature;
            ShowCpuGraph = showCpuGraph;
            DashboardScale = Math.Clamp(dashboardScale, 80, 140);
            ShowRefreshButton = showRefreshButton;
            ToggleLidActionOnAcPower = toggleLidActionOnAcPower;
            ToggleLidActionOnBatteryPower = toggleLidActionOnBatteryPower;
        }

        internal HashSet<string> VisibleAiProviderIds { get; }
        internal bool ShowCpu { get; set; }
        internal bool ShowSystem { get; set; }
        internal bool ShowUser { get; set; }
        internal bool ShowIdle { get; set; }
        internal bool ShowMemory { get; set; }
        internal bool ShowTemperature { get; set; }
        internal bool ShowCpuGraph { get; set; }
        internal int DashboardScale { get; set; }
        internal bool ShowRefreshButton { get; set; }
        internal bool ToggleLidActionOnAcPower { get; set; }
        internal bool ToggleLidActionOnBatteryPower { get; set; }

        internal bool HasSystemContent =>
            ShowCpu || ShowSystem || ShowUser || ShowIdle || ShowMemory || ShowTemperature || ShowCpuGraph;

        internal static DashboardDisplaySettings Load()
        {
            var configuredProviders = (UserSettings.Default.VisibleAiProviders ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (configuredProviders.Length == 0) configuredProviders = ["Codex"];

            return new DashboardDisplaySettings(
                configuredProviders,
                UserSettings.Default.ShowCpu,
                UserSettings.Default.ShowSystem,
                UserSettings.Default.ShowUser,
                UserSettings.Default.ShowIdle,
                UserSettings.Default.ShowMemory,
                UserSettings.Default.ShowTemperature,
                UserSettings.Default.ShowCpuGraph,
                UserSettings.Default.DashboardScale,
                UserSettings.Default.ShowRefreshButton,
                UserSettings.Default.ToggleLidActionOnAcPower,
                UserSettings.Default.ToggleLidActionOnBatteryPower
            );
        }

        internal DashboardDisplaySettings Clone()
        {
            return new DashboardDisplaySettings(
                VisibleAiProviderIds,
                ShowCpu,
                ShowSystem,
                ShowUser,
                ShowIdle,
                ShowMemory,
                ShowTemperature,
                ShowCpuGraph,
                DashboardScale,
                ShowRefreshButton,
                ToggleLidActionOnAcPower,
                ToggleLidActionOnBatteryPower
            );
        }

        internal void Save()
        {
            UserSettings.Default.VisibleAiProviders = string.Join(",", VisibleAiProviderIds.Order(StringComparer.OrdinalIgnoreCase));
            UserSettings.Default.ShowCpu = ShowCpu;
            UserSettings.Default.ShowSystem = ShowSystem;
            UserSettings.Default.ShowUser = ShowUser;
            UserSettings.Default.ShowIdle = ShowIdle;
            UserSettings.Default.ShowMemory = ShowMemory;
            UserSettings.Default.ShowTemperature = ShowTemperature;
            UserSettings.Default.ShowCpuGraph = ShowCpuGraph;
            UserSettings.Default.DashboardScale = DashboardScale;
            UserSettings.Default.ShowRefreshButton = ShowRefreshButton;
            UserSettings.Default.ToggleLidActionOnAcPower = ToggleLidActionOnAcPower;
            UserSettings.Default.ToggleLidActionOnBatteryPower = ToggleLidActionOnBatteryPower;
            UserSettings.Default.Save();
        }
    }

    internal sealed class AiProviderDefinition
    {
        internal AiProviderDefinition(
            string id,
            string displayName,
            Func<bool> detector,
            Func<CodexUsageInfo> reader
        )
        {
            Id = id;
            DisplayName = displayName;
            Detector = detector;
            Reader = reader;
        }

        internal string Id { get; }
        internal string DisplayName { get; }
        internal Func<bool> Detector { get; }
        internal Func<CodexUsageInfo> Reader { get; }
        internal bool IsDetected => Detector();
    }

    internal sealed class AiUsageCard
    {
        internal AiUsageCard(string providerId, string displayName, CodexUsageInfo usage)
        {
            ProviderId = providerId;
            DisplayName = displayName;
            Usage = usage;
        }

        internal string ProviderId { get; }
        internal string DisplayName { get; }
        internal CodexUsageInfo Usage { get; }
    }

    internal static class AiProviderCatalog
    {
        internal static IReadOnlyList<AiProviderDefinition> GetDefinitions(CodexUsageRepository codexRepository)
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return
            [
                new AiProviderDefinition(
                    "Codex",
                    "Codex",
                    () => codexRepository.IsAvailable,
                    codexRepository.Get
                ),
                new AiProviderDefinition(
                    "ClaudeCode",
                    "Claude Code",
                    () => IsPathOrProcessDetected(
                        [
                            Path.Combine(userProfile, ".claude"),
                            Path.Combine(userProfile, ".claude.json")
                        ],
                        "claude"
                    ),
                    () => CreateUnavailableUsage("Claude Code")
                ),
                new AiProviderDefinition(
                    "GeminiCli",
                    "Gemini CLI",
                    () => IsPathOrProcessDetected(
                        [Path.Combine(userProfile, ".gemini")],
                        "gemini"
                    ),
                    () => CreateUnavailableUsage("Gemini CLI")
                ),
                new AiProviderDefinition(
                    "CopilotCli",
                    "GitHub Copilot CLI",
                    () => IsPathOrProcessDetected(
                        [Path.Combine(userProfile, ".copilot")],
                        "copilot"
                    ),
                    () => CreateUnavailableUsage("GitHub Copilot CLI")
                )
            ];
        }

        private static bool IsPathOrProcessDetected(IReadOnlyList<string> paths, string processName)
        {
            if (paths.Any(File.Exists) || paths.Any(Directory.Exists)) return true;

            try
            {
                return Process.GetProcessesByName(processName).Length > 0;
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        private static CodexUsageInfo CreateUnavailableUsage(string displayName)
        {
            var metrics = new[]
            {
                new CodexMetricInfo("Status", "Detected; usage data unavailable", null)
            };
            return new CodexUsageInfo(
                displayName,
                metrics,
                null,
                $"{displayName}: usage data unavailable",
                $"{displayName}: usage data unavailable"
            );
        }
    }

    internal sealed class DashboardDisplaySettingsForm : Form
    {
        private static readonly Color SurfaceColor = Color.FromArgb(31, 50, 68);
        private static readonly Color BackgroundColor = Color.FromArgb(27, 43, 59);
        private static readonly Color TextColor = Color.FromArgb(236, 242, 247);
        private static readonly Color SecondaryTextColor = Color.FromArgb(199, 211, 222);
        private readonly IReadOnlyList<AiProviderDefinition> providerDefinitions;
        private readonly DashboardDisplaySettings initialSettings;
        private readonly Dictionary<string, CheckBox> providerChecks = new(StringComparer.OrdinalIgnoreCase);
        private readonly CheckBox showCpuCheck;
        private readonly CheckBox showSystemCheck;
        private readonly CheckBox showUserCheck;
        private readonly CheckBox showIdleCheck;
        private readonly CheckBox showMemoryCheck;
        private readonly CheckBox showTemperatureCheck;
        private readonly CheckBox showCpuGraphCheck;
        private readonly ComboBox dashboardScaleCombo;
        private readonly CheckBox showRefreshButtonCheck;
        private readonly CheckBox toggleLidActionOnAcPowerCheck;
        private readonly CheckBox toggleLidActionOnBatteryPowerCheck;
        private readonly CapsLockLidActionService? lidActionService;
        private readonly Label lidActionStatusLabel;
        private readonly Button lidActionButton;

        internal DashboardDisplaySettings? Result { get; private set; }

        internal DashboardDisplaySettingsForm(
            IReadOnlyList<AiProviderDefinition> definitions,
            DashboardDisplaySettings settings,
            CapsLockLidActionService? lidActionService = null
        )
        {
            providerDefinitions = definitions;
            initialSettings = settings.Clone();
            this.lidActionService = lidActionService;

            Text = "表示設定";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(440, 660);
            BackColor = BackgroundColor;
            ForeColor = TextColor;
            Font = new Font("Segoe UI", 10f);

            var bodyScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = BackgroundColor
            };
            var bodyPanel = new Panel
            {
                Location = Point.Empty,
                Size = new Size(440, 650),
                BackColor = BackgroundColor
            };
            bodyScroll.Controls.Add(bodyPanel);
            Controls.Add(bodyScroll);

            var title = new Label
            {
                AutoSize = true,
                Text = "表示する項目",
                Font = new Font("Segoe UI Semibold", 16f, FontStyle.Bold),
                Location = new Point(22, 18)
            };
            bodyPanel.Controls.Add(title);

            var help = new Label
            {
                AutoSize = false,
                Size = new Size(394, 38),
                Text = "検出されたAIとシステム情報を個別に表示／非表示できます。",
                ForeColor = SecondaryTextColor,
                Location = new Point(23, 52)
            };
            bodyPanel.Controls.Add(help);

            var sizeGroup = new GroupBox
            {
                Text = "ダッシュボードサイズ",
                ForeColor = TextColor,
                Location = new Point(18, 94),
                Size = new Size(404, 58)
            };
            bodyPanel.Controls.Add(sizeGroup);

            var sizeLabel = new Label
            {
                AutoSize = true,
                Text = "拡大率",
                ForeColor = SecondaryTextColor,
                Location = new Point(18, 24)
            };
            sizeGroup.Controls.Add(sizeLabel);

            dashboardScaleCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(92, 20),
                Size = new Size(105, 28)
            };
            foreach (var scale in new[] { 80, 90, 100, 110, 120, 130, 140 })
            {
                dashboardScaleCombo.Items.Add($"{scale}%");
            }
            dashboardScaleCombo.SelectedItem = $"{initialSettings.DashboardScale}%";
            sizeGroup.Controls.Add(dashboardScaleCombo);

            showRefreshButtonCheck = new CheckBox
            {
                AutoSize = true,
                Text = "更新ボタンを表示",
                Checked = initialSettings.ShowRefreshButton,
                ForeColor = TextColor,
                Location = new Point(215, 24)
            };
            sizeGroup.Controls.Add(showRefreshButtonCheck);

            var aiGroupHeight = Math.Max(175, 48 + providerDefinitions.Count * 32);
            var aiGroup = new GroupBox
            {
                Text = "AI使用量",
                ForeColor = TextColor,
                Location = new Point(18, 164),
                Size = new Size(404, aiGroupHeight)
            };
            bodyPanel.Controls.Add(aiGroup);

            var providerY = 28;
            foreach (var definition in providerDefinitions)
            {
                var detected = definition.IsDetected;
                var check = new CheckBox
                {
                    AutoSize = true,
                    Text = $"{definition.DisplayName} {(detected ? "（検出済み）" : "（未検出）")}",
                    Checked = initialSettings.VisibleAiProviderIds.Contains(definition.Id),
                    Enabled = detected || initialSettings.VisibleAiProviderIds.Contains(definition.Id),
                    ForeColor = detected ? TextColor : SecondaryTextColor,
                    Location = new Point(18, providerY)
                };
                providerChecks[definition.Id] = check;
                aiGroup.Controls.Add(check);
                providerY += 32;
            }

            var systemTop = 164 + aiGroupHeight + 13;
            var systemGroup = new GroupBox
            {
                Text = "システム情報",
                ForeColor = TextColor,
                Location = new Point(18, systemTop),
                Size = new Size(404, 220)
            };
            bodyPanel.Controls.Add(systemGroup);

            showCpuCheck = AddSystemCheck(systemGroup, "CPU", initialSettings.ShowCpu, 28);
            showSystemCheck = AddSystemCheck(systemGroup, "System", initialSettings.ShowSystem, 56);
            showUserCheck = AddSystemCheck(systemGroup, "User", initialSettings.ShowUser, 84);
            showIdleCheck = AddSystemCheck(systemGroup, "Idle", initialSettings.ShowIdle, 112);
            showMemoryCheck = AddSystemCheck(systemGroup, "Memory", initialSettings.ShowMemory, 140);
            showTemperatureCheck = AddSystemCheck(systemGroup, "温度", initialSettings.ShowTemperature, 168);
            showCpuGraphCheck = AddSystemCheck(systemGroup, "CPUグラフ", initialSettings.ShowCpuGraph, 196);

            var lidGroup = new GroupBox
            {
                Text = "Caps Lockで切り替える対象",
                ForeColor = TextColor,
                Location = new Point(18, systemTop + 232),
                Size = new Size(404, 178)
            };
            bodyPanel.Controls.Add(lidGroup);

            lidActionStatusLabel = new Label
            {
                AutoSize = false,
                Text = lidActionService is null ? "現在の設定：利用不可" : "現在の設定：確認中…",
                ForeColor = SecondaryTextColor,
                Location = new Point(18, 22),
                Size = new Size(368, 38)
            };
            lidGroup.Controls.Add(lidActionStatusLabel);

            lidActionButton = new Button
            {
                Text = "今すぐ切り替え",
                Enabled = lidActionService is not null,
                Location = new Point(18, 64),
                Size = new Size(180, 36),
                UseVisualStyleBackColor = true
            };
            lidActionButton.Click += async (sender, e) => await ToggleLidActionAsync();
            lidGroup.Controls.Add(lidActionButton);

            toggleLidActionOnAcPowerCheck = new CheckBox
            {
                AutoSize = true,
                Text = "電源接続時の設定を切り替える",
                Checked = initialSettings.ToggleLidActionOnAcPower,
                Enabled = lidActionService is not null,
                ForeColor = TextColor,
                Location = new Point(18, 108)
            };
            lidGroup.Controls.Add(toggleLidActionOnAcPowerCheck);

            toggleLidActionOnBatteryPowerCheck = new CheckBox
            {
                AutoSize = true,
                Text = "バッテリー使用時の設定を切り替える",
                Checked = initialSettings.ToggleLidActionOnBatteryPower,
                Enabled = lidActionService is not null,
                ForeColor = TextColor,
                Location = new Point(18, 136)
            };
            lidGroup.Controls.Add(toggleLidActionOnBatteryPowerCheck);

            bodyPanel.Height = Math.Max(650, lidGroup.Bottom + 18);
            bodyScroll.AutoScrollMinSize = bodyPanel.Size;

            if (lidActionService is not null)
            {
                lidActionService.StateChanged += HandleLidActionStateChanged;
                lidActionService.Failed += HandleLidActionFailed;
                Shown += async (sender, e) => await RefreshLidActionButtonAsync();
                FormClosed += (sender, e) =>
                {
                    lidActionService.StateChanged -= HandleLidActionStateChanged;
                    lidActionService.Failed -= HandleLidActionFailed;
                };
            }

            var actionPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = BackgroundColor
            };
            Controls.Add(actionPanel);

            var saveButton = new Button
            {
                Text = "保存",
                DialogResult = DialogResult.OK,
                Location = new Point(222, 11),
                Size = new Size(82, 36),
                UseVisualStyleBackColor = true
            };
            saveButton.Click += (sender, e) => SaveResult();
            actionPanel.Controls.Add(saveButton);

            var cancelButton = new Button
            {
                Text = "キャンセル",
                DialogResult = DialogResult.Cancel,
                Location = new Point(312, 11),
                Size = new Size(92, 36),
                UseVisualStyleBackColor = true
            };
            actionPanel.Controls.Add(cancelButton);
            AcceptButton = saveButton;
            CancelButton = cancelButton;
        }

        private CheckBox AddSystemCheck(Control parent, string text, bool value, int top)
        {
            var check = new CheckBox
            {
                AutoSize = true,
                Text = text,
                Checked = value,
                ForeColor = TextColor,
                Location = new Point(18, top)
            };
            parent.Controls.Add(check);
            return check;
        }

        private async Task RefreshLidActionButtonAsync()
        {
            if (lidActionService is null || IsDisposed) return;

            try
            {
                var settings = await Task.Run(LidPowerSettings.Read);
                HandleLidActionStateChanged(settings);
            }
            catch (Exception exception)
            {
                HandleLidActionFailed(exception);
            }
        }

        private async Task ToggleLidActionAsync()
        {
            if (lidActionService is null) return;
            lidActionButton.Enabled = false;
            lidActionButton.Text = "ふた閉じ：切り替え中…";
            await lidActionService.ToggleAsync();
            if (!IsDisposed)
            {
                lidActionButton.Enabled = toggleLidActionOnAcPowerCheck.Checked
                    || toggleLidActionOnBatteryPowerCheck.Checked;
            }
        }

        private void HandleLidActionStateChanged(LidSettings settings)
        {
            if (IsDisposed) return;
            lidActionButton.Enabled = toggleLidActionOnAcPowerCheck.Checked
                || toggleLidActionOnBatteryPowerCheck.Checked;
            lidActionStatusLabel.Text = $"電源接続時：{GetLidActionText(settings.AcPower)}\nバッテリー使用時：{GetLidActionText(settings.BatteryPower)}";
        }

        private void HandleLidActionFailed(Exception exception)
        {
            if (IsDisposed) return;
            lidActionButton.Enabled = false;
            toggleLidActionOnAcPowerCheck.Enabled = false;
            toggleLidActionOnBatteryPowerCheck.Enabled = false;
            lidActionStatusLabel.Text = "現在の設定：利用不可";
        }

        private static string GetLidActionText(LidAction action) => action switch
        {
            LidAction.Sleep => "スリープ",
            LidAction.DoNothing => "何もしない",
            LidAction.Hibernate => "休止状態",
            LidAction.Shutdown => "シャットダウン",
            _ => "設定が混在"
        };

        private void SaveResult()
        {
            var result = initialSettings.Clone();
            result.VisibleAiProviderIds.Clear();
            foreach (var definition in providerDefinitions)
            {
                if (providerChecks[definition.Id].Checked)
                {
                    result.VisibleAiProviderIds.Add(definition.Id);
                }
            }

            result.ShowCpu = showCpuCheck.Checked;
            result.ShowSystem = showSystemCheck.Checked;
            result.ShowUser = showUserCheck.Checked;
            result.ShowIdle = showIdleCheck.Checked;
            result.ShowMemory = showMemoryCheck.Checked;
            result.ShowTemperature = showTemperatureCheck.Checked;
            result.ShowCpuGraph = showCpuGraphCheck.Checked;
            if (dashboardScaleCombo.SelectedItem is string scaleText
                && int.TryParse(scaleText.TrimEnd('%'), out var scale))
            {
                result.DashboardScale = scale;
            }
            result.ShowRefreshButton = showRefreshButtonCheck.Checked;
            result.ToggleLidActionOnAcPower = toggleLidActionOnAcPowerCheck.Checked;
            result.ToggleLidActionOnBatteryPower = toggleLidActionOnBatteryPowerCheck.Checked;
            Result = result;
        }
    }
}
