// Copyright 2026
//
// Licensed under the Apache License, Version 2.0.

using System.Drawing.Drawing2D;
using System.Drawing.Text;
using FormsTimer = System.Windows.Forms.Timer;

namespace RunCat365
{
    internal sealed class DashboardForm : Form
    {
        private readonly Panel scrollViewport;
        private readonly DashboardView dashboardView;
        private readonly FormsTimer hoverTimer;
        private Point triggerPoint;
        private bool autoHide;

        internal DashboardForm(Action showDisplaySettings, Action refreshDashboard)
        {
            FormBorderStyle = FormBorderStyle.None;
            Text = "RunCat 365 Dashboard";
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(430, 580);
            BackColor = DashboardView.BackgroundColor;

            scrollViewport = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = DashboardView.BackgroundColor,
                TabStop = false
            };
            dashboardView = new DashboardView(showDisplaySettings, refreshDashboard)
            {
                Location = Point.Empty
            };
            scrollViewport.Controls.Add(dashboardView);
            Controls.Add(scrollViewport);
            hoverTimer = new FormsTimer { Interval = 80 };
            hoverTimer.Tick += (sender, e) => HideWhenPointerLeaves();
            FormClosed += (sender, e) => hoverTimer.Dispose();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WsExNoActivate = 0x08000000;
                var parameters = base.CreateParams;
                parameters.ExStyle |= WsExNoActivate;
                return parameters;
            }
        }

        internal void UpdateSnapshot(
            CPUInfo cpuInfo,
            IReadOnlyList<float> cpuHistory,
            MemoryInfo memoryInfo,
            TemperatureInfo? temperatureInfo,
            TemperatureUnit temperatureUnit,
            IReadOnlyList<AiUsageCard> aiUsages,
            DashboardDisplaySettings displaySettings
        )
        {
            dashboardView.SetData(
                cpuInfo,
                cpuHistory,
                memoryInfo,
                temperatureInfo,
                temperatureUnit,
                aiUsages,
                displaySettings
            );
            var preferredSize = dashboardView.GetPreferredSize();
            dashboardView.Size = preferredSize;
            SetViewportSize(preferredSize, Screen.FromPoint(Cursor.Position).WorkingArea, preserveScroll: true);
        }

        internal void ShowAtCursor(bool hideWhenPointerLeaves)
        {
            var cursor = Cursor.Position;
            triggerPoint = cursor;
            autoHide = hideWhenPointerLeaves;
            var screen = Screen.FromPoint(cursor);
            var workArea = screen.WorkingArea;
            SetViewportSize(dashboardView.Size, workArea, preserveScroll: true);
            var x = Math.Clamp(cursor.X - Width + 24, workArea.Left, workArea.Right - Width);
            var y = cursor.Y - Height - 12;
            if (y < workArea.Top)
            {
                y = Math.Clamp(cursor.Y + 12, workArea.Top, workArea.Bottom - Height);
            }

            Location = new Point(x, y);
            Show();
            BringToFront();
            if (autoHide) hoverTimer.Start();
            else hoverTimer.Stop();
        }

        private void SetViewportSize(Size preferredSize, Rectangle workArea, bool preserveScroll)
        {
            var oldScroll = scrollViewport.AutoScrollPosition;
            var maxWidth = Math.Max(320, workArea.Width - 32);
            var maxHeight = Math.Max(220, workArea.Height - 32);
            var viewportSize = new Size(
                Math.Min(Math.Max(320, preferredSize.Width), maxWidth),
                Math.Min(Math.Max(220, preferredSize.Height), maxHeight)
            );

            scrollViewport.AutoScrollMinSize = preferredSize;
            if (ClientSize != viewportSize) ClientSize = viewportSize;

            if (preserveScroll)
            {
                scrollViewport.AutoScrollPosition = new Point(-oldScroll.X, -oldScroll.Y);
            }
        }

        private void HideWhenPointerLeaves()
        {
            if (!Visible || !autoHide) return;

            var pointer = Cursor.Position;
            var iconArea = new Rectangle(triggerPoint.X - 14, triggerPoint.Y - 14, 28, 28);
            var dashboardArea = RectangleToScreen(ClientRectangle);
            if (!iconArea.Contains(pointer) && !dashboardArea.Contains(pointer))
            {
                hoverTimer.Stop();
                Hide();
            }
        }
    }

    internal sealed class DashboardView : Control
    {
        internal static readonly Color BackgroundColor = Color.FromArgb(27, 43, 59);
        private static readonly Color CardColor = Color.FromArgb(31, 50, 68);
        private static readonly Color BorderColor = Color.FromArgb(79, 103, 124);
        private static readonly Color PrimaryTextColor = Color.FromArgb(236, 242, 247);
        private static readonly Color SecondaryTextColor = Color.FromArgb(199, 211, 222);
        private static readonly Color AccentColor = Color.FromArgb(255, 137, 18);
        private static readonly Color TrackColor = Color.FromArgb(35, 53, 70);
        private readonly Action showDisplaySettings;
        private readonly Action refreshDashboard;
        private CPUInfo cpuInfo;
        private IReadOnlyList<float> cpuHistory = [];
        private MemoryInfo memoryInfo;
        private TemperatureInfo? temperatureInfo;
        private TemperatureUnit temperatureUnit = TemperatureUnit.System;
        private IReadOnlyList<AiUsageCard> aiUsages = [];
        private DashboardDisplaySettings displaySettings = DashboardDisplaySettings.Load();
        private const int HeaderHeight = 66;
        private int systemCardTop = HeaderHeight;
        private int systemCardHeight;
        private readonly List<(string Label, string Value)> systemItems = [];
        private float ScaleFactor => Math.Clamp(displaySettings.DashboardScale, 80, 140) / 100f;
        private int RenderWidth => Math.Max(1, (int)Math.Round(Width / ScaleFactor));
        private int RenderHeight => Math.Max(1, (int)Math.Round(Height / ScaleFactor));

        internal DashboardView(Action showDisplaySettings, Action refreshDashboard)
        {
            this.showDisplaySettings = showDisplaySettings;
            this.refreshDashboard = refreshDashboard;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true
            );
            BackColor = BackgroundColor;
            MinimumSize = Size.Empty;
            // The dashboard uses WS_EX_NOACTIVATE so it can appear without
            // stealing focus from the app being used. In that mode WinForms
            // may not raise MouseClick reliably, while MouseUp still arrives.
            MouseUp += HandleMouseUp;
            MouseMove += HandleMouseMove;
        }

        internal void SetData(
            CPUInfo cpu,
            IReadOnlyList<float> history,
            MemoryInfo memory,
            TemperatureInfo? temperature,
            TemperatureUnit unit,
            IReadOnlyList<AiUsageCard> usages,
            DashboardDisplaySettings settings
        )
        {
            cpuInfo = cpu;
            cpuHistory = history;
            memoryInfo = memory;
            temperatureInfo = temperature;
            temperatureUnit = unit;
            aiUsages = usages;
            displaySettings = settings.Clone();
            Invalidate();
        }

        internal Size GetPreferredSize()
        {
            using var titleFont = new Font("Segoe UI Semibold", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font("Segoe UI Semibold", 18f, FontStyle.Bold, GraphicsUnit.Pixel);

            BuildSystemItems();
            var requiredTextWidth = 0;
            foreach (var item in systemItems)
            {
                requiredTextWidth = Math.Max(
                    requiredTextWidth,
                    TextRenderer.MeasureText(
                        $"{item.Label}: {item.Value}",
                        bodyFont,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding
                    ).Width
                );
            }

            foreach (var card in aiUsages)
            {
                requiredTextWidth = Math.Max(
                    requiredTextWidth,
                    TextRenderer.MeasureText(
                        card.Usage.Title,
                        titleFont,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding
                    ).Width
                );
                foreach (var metric in card.Usage.Metrics)
                {
                    requiredTextWidth = Math.Max(
                        requiredTextWidth,
                        TextRenderer.MeasureText(
                            $"{metric.Title}: {metric.FormattedValue}",
                            bodyFont,
                            Size.Empty,
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding
                        ).Width
                    );
                }

                requiredTextWidth = Math.Max(
                    requiredTextWidth,
                    TextRenderer.MeasureText(
                        GetUpdatedText(card.Usage),
                        bodyFont,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding
                    ).Width
                );
            }

            // Keep a reasonable maximum width and let long content wrap inside
            // cards instead of pushing the whole dashboard off-screen.
            var logicalWidth = Math.Clamp(118 + requiredTextWidth + 30, 430, 760);
            systemCardTop = HeaderHeight;
            systemCardHeight = displaySettings.HasSystemContent ? CalculateSystemCardHeight() : 0;
            var currentTop = systemCardHeight > 0 ? systemCardTop + systemCardHeight + 18 : HeaderHeight;
            foreach (var card in aiUsages)
            {
                currentTop += CalculateAiCardHeight(card, logicalWidth) + 18;
            }

            var logicalHeight = Math.Max(110, currentTop + 2);
            var scale = ScaleFactor;
            return new Size(
                (int)Math.Ceiling(logicalWidth * scale),
                (int)Math.Ceiling(logicalHeight * scale)
            );
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            var scale = ScaleFactor;
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using var backgroundBrush = new SolidBrush(BackgroundColor);
            g.FillRectangle(backgroundBrush, new Rectangle(0, 0, RenderWidth, RenderHeight));

            DrawOuterFrame(g);
            DrawHeader(g);
            BuildSystemItems();
            systemCardHeight = displaySettings.HasSystemContent ? CalculateSystemCardHeight() : 0;
            var currentTop = systemCardHeight > 0 ? systemCardTop + systemCardHeight + 18 : HeaderHeight;
            if (systemCardHeight > 0)
            {
                DrawSystemCard(g);
            }

            foreach (var card in aiUsages)
            {
                DrawAiCard(g, card, currentTop);
                currentTop += CalculateAiCardHeight(card, RenderWidth) + 18;
            }
        }

        private void HandleMouseUp(object? sender, MouseEventArgs e)
        {
            var logicalPoint = new Point(
                (int)Math.Round(e.X / ScaleFactor),
                (int)Math.Round(e.Y / ScaleFactor)
            );
            if (e.Button == MouseButtons.Left
                && displaySettings.ShowRefreshButton
                && GetRefreshRectangle().Contains(logicalPoint))
            {
                refreshDashboard();
                return;
            }
            if (e.Button == MouseButtons.Left && GetMenuRectangle().Contains(logicalPoint))
            {
                showDisplaySettings();
            }
        }

        private void HandleMouseMove(object? sender, MouseEventArgs e)
        {
            var logicalPoint = new Point(
                (int)Math.Round(e.X / ScaleFactor),
                (int)Math.Round(e.Y / ScaleFactor)
            );
            Cursor = (displaySettings.ShowRefreshButton && GetRefreshRectangle().Contains(logicalPoint))
                || GetMenuRectangle().Contains(logicalPoint)
                ? Cursors.Hand
                : Cursors.Default;
        }

        private Rectangle GetRefreshRectangle() => new(RenderWidth - 110, 12, 40, 48);
        private Rectangle GetMenuRectangle() => new(RenderWidth - 72, 12, 58, 48);

        private void DrawOuterFrame(Graphics g)
        {
            var rect = new Rectangle(2, 2, RenderWidth - 5, RenderHeight - 5);
            using var path = CreateRoundedRectangle(rect, 24);
            using var fill = new SolidBrush(BackgroundColor);
            using var pen = new Pen(BorderColor, 1.5f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        private void DrawHeader(Graphics g)
        {
            using var titleFont = new Font("Segoe UI Semibold", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            var titleWidth = RenderWidth - (displaySettings.ShowRefreshButton ? 116 : 80);
            DrawText(g, "RunCat 365", titleFont, PrimaryTextColor, new Rectangle(28, 20, titleWidth, 34), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            using var menuPen = new Pen(SecondaryTextColor, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (displaySettings.ShowRefreshButton)
            {
                DrawRefreshIcon(g);
            }
            var x = RenderWidth - 42;
            for (var i = 0; i < 3; i++)
            {
                var y = 30 + i * 8;
                g.DrawLine(menuPen, x + 7, y, x + 25, y);
                using var dotBrush = new SolidBrush(SecondaryTextColor);
                g.FillEllipse(dotBrush, x, y - 2, 4, 4);
            }
        }

        private void DrawRefreshIcon(Graphics g)
        {
            var center = new Point(RenderWidth - 90, 36);
            using var pen = new Pen(SecondaryTextColor, 2.2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            var circle = new Rectangle(center.X - 10, center.Y - 10, 20, 20);
            g.DrawArc(pen, circle, 42, 285);
            g.DrawLines(pen, new[]
            {
                new Point(center.X + 8, center.Y - 9),
                new Point(center.X + 10, center.Y - 1),
                new Point(center.X + 2, center.Y - 3)
            });
        }

        private void BuildSystemItems()
        {
            systemItems.Clear();
            if (displaySettings.ShowCpu) systemItems.Add(("CPU", $"{cpuInfo.Total:0.0}%"));
            if (displaySettings.ShowSystem) systemItems.Add(("System", $"{cpuInfo.Kernel:0.0}%"));
            if (displaySettings.ShowUser) systemItems.Add(("User", $"{cpuInfo.User:0.0}%"));
            if (displaySettings.ShowIdle) systemItems.Add(("Idle", $"{cpuInfo.Idle:0.0}%"));
            if (displaySettings.ShowMemory) systemItems.Add(("Memory", $"{memoryInfo.MemoryLoad:0}%"));
            if (displaySettings.ShowTemperature) systemItems.Add(("Temperature", GetTemperatureValue()));
        }

        private void DrawSystemCard(Graphics g)
        {
            var card = new Rectangle(14, systemCardTop, RenderWidth - 28, systemCardHeight);
            DrawCard(g, card);
            DrawCpuIcon(g, new Point(54, card.Top + card.Height / 2));

            using var headlineFont = new Font("Segoe UI Semibold", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font("Segoe UI Semibold", 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            var textX = 118;
            var lineWidth = Math.Max(120, RenderWidth - textX - 30);
            var y = card.Top + 12;
            var hasCpuHeadline = displaySettings.ShowCpu;
            if (hasCpuHeadline)
            {
                var cpu = systemItems.First(item => item.Label == "CPU");
                DrawText(g, $"{cpu.Label}: {cpu.Value}", headlineFont, PrimaryTextColor, new Rectangle(textX, y, lineWidth, 30), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                y += 33;
            }

            foreach (var item in systemItems)
            {
                if (hasCpuHeadline && item.Label == "CPU") continue;
                DrawText(g, $"{item.Label}: {item.Value}", bodyFont, PrimaryTextColor, new Rectangle(textX + (hasCpuHeadline ? 22 : 0), y, lineWidth - (hasCpuHeadline ? 22 : 0), 24), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                y += 26;
            }

            if (displaySettings.ShowCpuGraph)
            {
                DrawCpuChart(g, new Rectangle(textX + 22, y + 3, Math.Max(60, RenderWidth - textX - 52), 32));
            }
        }

        private void DrawAiCard(Graphics g, AiUsageCard cardInfo, int top)
        {
            var card = new Rectangle(14, top, RenderWidth - 28, CalculateAiCardHeight(cardInfo, RenderWidth));
            DrawCard(g, card);
            DrawAiIcon(g, new Point(58, card.Top + card.Height / 2));

            using var titleFont = new Font("Segoe UI Semibold", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font("Segoe UI Semibold", 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            var lineWidth = Math.Max(120, RenderWidth - 142);
            var titleHeight = MeasureWrappedTextHeight(cardInfo.Usage.Title, titleFont, lineWidth);
            DrawText(g, cardInfo.Usage.Title, titleFont, PrimaryTextColor, new Rectangle(118, card.Top + 14, lineWidth, titleHeight), TextFormatFlags.Left, wrap: true);

            var y = card.Top + 14 + titleHeight + 8;
            foreach (var metric in cardInfo.Usage.Metrics)
            {
                var metricHeight = MeasureWrappedTextHeight($"{metric.Title}: {metric.FormattedValue}", bodyFont, lineWidth);
                DrawText(g, $"{metric.Title}: {metric.FormattedValue}", bodyFont, PrimaryTextColor, new Rectangle(118, y, lineWidth, metricHeight), TextFormatFlags.Left, wrap: true);
                y += metricHeight + 5;
                if (metric.NormalizedValue.HasValue)
                {
                    DrawProgressBar(g, new Rectangle(118, y, Math.Max(100, RenderWidth - 180), 16), metric.NormalizedValue.Value);
                    y += 24;
                }
            }

            var updatedHeight = MeasureWrappedTextHeight(GetUpdatedText(cardInfo.Usage), bodyFont, lineWidth);
            DrawText(g, GetUpdatedText(cardInfo.Usage), bodyFont, SecondaryTextColor, new Rectangle(118, card.Bottom - 14 - updatedHeight, lineWidth, updatedHeight), TextFormatFlags.Left, wrap: true);
        }

        private void DrawCard(Graphics g, Rectangle rect)
        {
            using var path = CreateRoundedRectangle(rect, 18);
            using var fill = new SolidBrush(CardColor);
            using var pen = new Pen(BorderColor, 1.3f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        private void DrawProgressBar(Graphics g, Rectangle rect, double normalizedValue)
        {
            using var path = CreateRoundedRectangle(rect, 2);
            using var trackBrush = new SolidBrush(TrackColor);
            using var borderPen = new Pen(AccentColor, 1.2f);
            g.FillPath(trackBrush, path);
            g.DrawPath(borderPen, path);

            var fillWidth = (int)Math.Round((rect.Width - 2) * Math.Clamp(normalizedValue, 0.0, 1.0));
            if (fillWidth <= 0) return;
            using var fillBrush = new SolidBrush(AccentColor);
            g.FillRectangle(fillBrush, rect.X + 1, rect.Y + 1, fillWidth, rect.Height - 2);
        }

        private void DrawCpuChart(Graphics g, Rectangle rect)
        {
            using var baselinePen = new Pen(Color.FromArgb(91, 108, 121), 1f);
            g.DrawLine(baselinePen, rect.Left, rect.Bottom, rect.Right, rect.Bottom);
            if (cpuHistory.Count < 2) return;

            var points = new List<PointF> { new(rect.Left, rect.Bottom) };
            for (var i = 0; i < cpuHistory.Count; i++)
            {
                var x = rect.Left + (rect.Width - 1) * i / (float)(cpuHistory.Count - 1);
                var y = rect.Bottom - Math.Clamp(cpuHistory[i], 0f, 100f) / 100f * rect.Height;
                points.Add(new PointF(x, y));
            }
            points.Add(new PointF(rect.Right, rect.Bottom));
            using var chartPath = new GraphicsPath();
            chartPath.AddPolygon(points.ToArray());
            using var fill = new SolidBrush(AccentColor);
            g.FillPath(fill, chartPath);
        }

        private void DrawCpuIcon(Graphics g, Point center)
        {
            using var pen = new Pen(PrimaryTextColor, 2f);
            var body = new Rectangle(center.X - 14, center.Y - 14, 28, 28);
            g.DrawRectangle(pen, body);
            g.DrawRectangle(pen, new Rectangle(center.X - 7, center.Y - 7, 14, 14));
            for (var i = -1; i <= 1; i++)
            {
                g.DrawLine(pen, center.X - 20, center.Y + i * 7, center.X - 14, center.Y + i * 7);
                g.DrawLine(pen, center.X + 14, center.Y + i * 7, center.X + 20, center.Y + i * 7);
                g.DrawLine(pen, center.X + i * 7, center.Y - 20, center.X + i * 7, center.Y - 14);
                g.DrawLine(pen, center.X + i * 7, center.Y + 14, center.X + i * 7, center.Y + 20);
            }
        }

        private void DrawAiIcon(Graphics g, Point center)
        {
            using var pen = new Pen(PrimaryTextColor, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            var points = new[]
            {
                new Point(center.X, center.Y - 25),
                new Point(center.X + 7, center.Y - 10),
                new Point(center.X + 23, center.Y - 16),
                new Point(center.X + 13, center.Y),
                new Point(center.X + 25, center.Y + 13),
                new Point(center.X + 7, center.Y + 10),
                new Point(center.X, center.Y + 25),
                new Point(center.X - 7, center.Y + 10),
                new Point(center.X - 23, center.Y + 16),
                new Point(center.X - 13, center.Y),
                new Point(center.X - 25, center.Y - 13),
                new Point(center.X - 7, center.Y - 10),
                new Point(center.X, center.Y - 25)
            };
            g.DrawLines(pen, points);
            g.DrawLine(pen, center.X - 22, center.Y - 4, center.X + 22, center.Y + 4);
        }

        private int CalculateSystemCardHeight()
        {
            if (!displaySettings.HasSystemContent) return 0;
            var bodyCount = systemItems.Count - (displaySettings.ShowCpu ? 1 : 0);
            return 20 + (displaySettings.ShowCpu ? 32 : 0) + bodyCount * 26 + (displaySettings.ShowCpuGraph ? 42 : 0) + 12;
        }

        private static int CalculateAiCardHeight(AiUsageCard card, int logicalWidth)
        {
            using var titleFont = new Font("Segoe UI Semibold", 24f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var bodyFont = new Font("Segoe UI Semibold", 18f, FontStyle.Bold, GraphicsUnit.Pixel);
            var lineWidth = Math.Max(120, logicalWidth - 142);
            var contentHeight = 14 + MeasureWrappedTextHeight(card.Usage.Title, titleFont, lineWidth) + 8;
            foreach (var metric in card.Usage.Metrics)
            {
                contentHeight += MeasureWrappedTextHeight($"{metric.Title}: {metric.FormattedValue}", bodyFont, lineWidth) + 5;
                if (metric.NormalizedValue.HasValue) contentHeight += 25;
            }

            contentHeight += 8 + MeasureWrappedTextHeight(GetUpdatedText(card.Usage), bodyFont, lineWidth) + 14;
            return Math.Max(240, contentHeight);
        }

        private string GetTemperatureValue()
        {
            return temperatureInfo.HasValue
                ? temperatureInfo.Value.GetDescription(temperatureUnit)
                : "unavailable";
        }

        private static string GetUpdatedText(CodexUsageInfo usage)
        {
            return usage.LastUpdatedDate.HasValue
                ? $"Last updated: {FormatRelativeTime(usage.LastUpdatedDate.Value)}"
                : "Last updated: waiting for data";
        }

        private static int MeasureWrappedTextHeight(string text, Font font, int width)
        {
            var measured = TextRenderer.MeasureText(
                text,
                font,
                new Size(Math.Max(1, width), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
            );
            return Math.Max(font.Height + 2, measured.Height + 2);
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, Rectangle rect, TextFormatFlags flags, bool wrap = false)
        {
            // TextRenderer uses device pixels and does not reliably follow the
            // dashboard's Graphics transform. That made the glyphs stay large
            // while their rows became smaller at 80%. GDI+ text follows the
            // same transform as the cards, keeping size and line spacing in sync.
            using var brush = new SolidBrush(color);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap,
                Trimming = wrap
                    ? StringTrimming.None
                    : (flags & TextFormatFlags.EndEllipsis) != 0
                    ? StringTrimming.EllipsisCharacter
                    : StringTrimming.None
            };
            g.DrawString(text, font, brush, new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), format);
        }

        private static GraphicsPath CreateRoundedRectangle(Rectangle rect, int radius)
        {
            var diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static string FormatRelativeTime(DateTimeOffset timestamp)
        {
            var elapsed = DateTimeOffset.UtcNow - timestamp.ToUniversalTime();
            if (elapsed.TotalSeconds < 60) return "just now";
            if (elapsed.TotalMinutes < 60) return $"{Math.Max(1, (int)elapsed.TotalMinutes)} minutes ago";
            if (elapsed.TotalHours < 24) return $"{Math.Max(1, (int)elapsed.TotalHours)} hours ago";
            return $"{Math.Max(1, (int)elapsed.TotalDays)} days ago";
        }
    }
}
