// Copyright 2026 TK-tqkoyakik
//
//    Licensed under the Apache License, Version 2.0 (the "License");
//    you may not use this file except in compliance with the License.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace RunCat365
{
    internal enum LidAction
    {
        DoNothing = 0,
        Sleep = 1,
        Hibernate = 2,
        Shutdown = 3,
        Unknown = -1
    }

    internal sealed record LidSettings(LidAction AcPower, LidAction BatteryPower)
    {
        internal LidAction EffectiveAction => AcPower == BatteryPower ? AcPower : LidAction.Unknown;
    }

    // 常時タイマーや常駐プロセスを増やさず、既存のRunCatプロセスにだけ追加する機能。
    internal sealed class CapsLockLidActionService : IDisposable
    {
        private readonly SynchronizationContext uiContext;
        private readonly CapsLockKeyboardHook keyboardHook;
        private readonly SemaphoreSlim operationLock = new(1, 1);
        private volatile bool toggleAcPower = true;
        private volatile bool toggleBatteryPower = true;
        private bool disposed;

        internal event Action<LidSettings>? StateChanged;
        internal event Action<Exception>? Failed;

        internal CapsLockLidActionService()
        {
            uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            keyboardHook = new CapsLockKeyboardHook(() => !disposed && (toggleAcPower || toggleBatteryPower));
            keyboardHook.CapsLockPressed += HandleCapsLockPressed;
        }

        internal void ConfigureToggleTargets(bool acPower, bool batteryPower)
        {
            toggleAcPower = acPower;
            toggleBatteryPower = batteryPower;
        }

        internal async Task ToggleAsync()
        {
            if (disposed || !await operationLock.WaitAsync(0)) return;

            try
            {
                var changeAcPower = toggleAcPower;
                var changeBatteryPower = toggleBatteryPower;
                if (!changeAcPower && !changeBatteryPower) return;

                var current = await Task.Run(LidPowerSettings.Read);
                var targetAcPower = changeAcPower ? ToggleAction(current.AcPower) : current.AcPower;
                var targetBatteryPower = changeBatteryPower ? ToggleAction(current.BatteryPower) : current.BatteryPower;

                await Task.Run(() => LidPowerSettings.Set(
                    targetAcPower,
                    targetBatteryPower,
                    changeAcPower,
                    changeBatteryPower
                ));
                StateChanged?.Invoke(new LidSettings(targetAcPower, targetBatteryPower));
            }
            catch (Exception exception)
            {
                Failed?.Invoke(exception);
            }
            finally
            {
                operationLock.Release();
            }
        }

        private static LidAction ToggleAction(LidAction action) => action == LidAction.Sleep
            ? LidAction.DoNothing
            : LidAction.Sleep;

        internal async Task RefreshAsync()
        {
            if (disposed || !await operationLock.WaitAsync(0)) return;

            try
            {
                var current = await Task.Run(LidPowerSettings.Read);
                StateChanged?.Invoke(current);
            }
            catch (Exception exception)
            {
                // 設定メニューを開くだけで毎回エラー通知を出さない。
                Console.WriteLine($"Lid action refresh failed: {exception.Message}");
            }
            finally
            {
                operationLock.Release();
            }
        }

        private void HandleCapsLockPressed(object? sender, EventArgs e)
        {
            if (disposed) return;
            uiContext.Post(_ => _ = ToggleAsync(), null);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            keyboardHook.CapsLockPressed -= HandleCapsLockPressed;
            keyboardHook.Dispose();
            operationLock.Dispose();
            GC.SuppressFinalize(this);
        }
    }

    internal static class LidPowerSettings
    {
        private const string CurrentScheme = "SCHEME_CURRENT";
        private const string ButtonsSubgroup = "SUB_BUTTONS";
        private const string LidActionSettingGuid = "5ca83367-6e45-459f-a27b-476b1d01c936";
        private static readonly Regex HexValue = new(@"0x([0-9a-fA-F]+)", RegexOptions.Compiled);

        internal static LidSettings Read()
        {
            // LIDACTION is a hidden Windows power setting. /QUERY omits it,
            // while /QH includes it on systems that support lid actions.
            var result = RunPowerCfg("/QH", CurrentScheme, ButtonsSubgroup);
            var section = GetLidActionSection(result.Output);
            var values = HexValue.Matches(section)
                .Select(match => Convert.ToInt32(match.Groups[1].Value, 16))
                .ToArray();

            if (values.Length < 2)
            {
                throw new InvalidOperationException("ふた閉じ時の電源設定を読み取れませんでした。");
            }

            return new LidSettings(ToLidAction(values[0]), ToLidAction(values[1]));
        }

        internal static void Set(
            LidAction acPowerAction,
            LidAction batteryPowerAction,
            bool setAcPower,
            bool setBatteryPower
        )
        {
            if (setAcPower)
            {
                SetPowerValue("/SETACVALUEINDEX", acPowerAction);
            }

            if (setBatteryPower)
            {
                SetPowerValue("/SETDCVALUEINDEX", batteryPowerAction);
            }
        }

        private static void SetPowerValue(string command, LidAction action)
        {
            if (action is not (LidAction.Sleep or LidAction.DoNothing))
            {
                throw new ArgumentOutOfRangeException(nameof(action));
            }

            RunPowerCfg(command, CurrentScheme, ButtonsSubgroup, LidActionSettingGuid, ((int)action).ToString());
        }

        private static string GetLidActionSection(string output)
        {
            var lines = output.Split(["\r\n", "\n"], StringSplitOptions.None);
            var start = Array.FindIndex(
                lines,
                line => line.Contains(LidActionSettingGuid, StringComparison.OrdinalIgnoreCase)
            );
            if (start < 0)
            {
                throw new InvalidOperationException("このPCではふた閉じ設定を利用できません。");
            }

            var end = start + 1;
            while (end < lines.Length)
            {
                // powercfgの設定ブロックは、4つの空白で始まるGUID行から次へ切り替わる。
                if (lines[end].StartsWith("    ", StringComparison.Ordinal) &&
                    !lines[end].StartsWith("      ", StringComparison.Ordinal) &&
                    lines[end].Contains("GUID", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
                end++;
            }

            return string.Join(Environment.NewLine, lines[start..end]);
        }

        private static LidAction ToLidAction(int value) => value switch
        {
            0 => LidAction.DoNothing,
            1 => LidAction.Sleep,
            2 => LidAction.Hibernate,
            3 => LidAction.Shutdown,
            _ => LidAction.Unknown
        };

        private static PowerCfgResult RunPowerCfg(params string[] arguments)
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powercfg.exe",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            foreach (var argument in arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }

            if (!process.Start())
            {
                throw new InvalidOperationException("powercfg.exeを起動できませんでした。");
            }

            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(error) ? output : error;
                throw new InvalidOperationException($"Windowsの電源設定を変更できませんでした。{Environment.NewLine}{detail.Trim()}");
            }

            return new PowerCfgResult(output, error);
        }

        private sealed record PowerCfgResult(string Output, string Error);
    }

    internal sealed class CapsLockKeyboardHook : IDisposable
    {
        private const int WhKeyboardLl = 13;
        private const int WmKeyDown = 0x0100;
        private const int WmSysKeyDown = 0x0104;
        private const int WmKeyUp = 0x0101;
        private const int WmSysKeyUp = 0x0105;
        private const int VkCapital = 0x14;
        private readonly LowLevelKeyboardProc callback;
        private readonly Func<bool> shouldSuppress;
        private IntPtr hookHandle;
        private bool disposed;

        internal event EventHandler? CapsLockPressed;

        internal CapsLockKeyboardHook(Func<bool> shouldSuppress)
        {
            this.shouldSuppress = shouldSuppress;
            callback = HookCallback;
            hookHandle = SetWindowsHookEx(WhKeyboardLl, callback, GetModuleHandle(null), 0);
            if (hookHandle == IntPtr.Zero)
            {
                throw new InvalidOperationException("Caps Lockキーの監視を開始できませんでした。");
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (hookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hookHandle);
                hookHandle = IntPtr.Zero;
            }
            GC.SuppressFinalize(this);
        }

        private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && shouldSuppress() && Marshal.ReadInt32(lParam) == VkCapital)
            {
                var message = wParam.ToInt32();
                if (message is WmKeyDown or WmSysKeyDown)
                {
                    CapsLockPressed?.Invoke(this, EventArgs.Empty);
                }

                // 本来のCaps Lock入力とLED状態の切り替えを止める。
                if (message is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp)
                {
                    return (IntPtr)1;
                }
            }

            return CallNextHookEx(hookHandle, code, wParam, lParam);
        }

        private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr moduleHandle, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string? moduleName);
    }
}
