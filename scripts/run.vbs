Set sh = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
rootDir = fso.GetParentFolderName(fso.GetParentFolderName(WScript.ScriptFullName))
exePath = rootDir & "\DeadlineWidget.exe"
If fso.FileExists(exePath) Then
    sh.Run """" & exePath & """", 1, False
End If
