@echo off
cd /d "%~dp0"

set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "SPEECH=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\System.Speech.dll"

if not exist "%CSC%" (
    echo The .NET Framework compiler was not found.
    pause
    exit /b 1
)
if not exist "%SPEECH%" (
    echo The Windows speech library was not found.
    pause
    exit /b 1
)

"%CSC%" /nologo /target:winexe /out:Assistant.exe /win32icon:Friday.ico /resource:Friday.ico,AssistantIcon.ico /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll /reference:"%SPEECH%" Assistant.cs AssistantMenu.cs AssistantDisplay.cs AssistantApps.cs

if errorlevel 1 (
    echo Build failed. Review the errors above.
    pause
    exit /b 1
) else (
    echo Assistant built successfully!
)
pause


