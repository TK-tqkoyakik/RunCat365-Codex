Option Explicit

Dim shell, wmi, process, folder, exePath
Set shell = CreateObject("WScript.Shell")
Set wmi = GetObject("winmgmts:\\.\root\cimv2")

folder = shell.ExpandEnvironmentStrings("%LOCALAPPDATA%") & "\RunCat-Codex"
exePath = folder & "\RunCat 365.exe"

For Each process In wmi.ExecQuery("SELECT * FROM Win32_Process WHERE Name='RunCat365.exe' OR Name='RunCat 365.exe'")
    If Not IsNull(process.ExecutablePath) Then process.Terminate()
Next

WScript.Sleep 800
shell.CurrentDirectory = folder
shell.Run Chr(34) & exePath & Chr(34), 0, False
