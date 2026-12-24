Desktop Assistant

Open Assistant.exe when your computer permits it to run.
Right-click its custom icon near the clock for the dark menu.

Change the name
1. Open properties.ini in Notepad.
2. Change assistant_name=Friday to e.g. assistant_name=Nova.
3. Save, exit the assistant from its tray menu, and reopen it.
4. Say "Hey Nova, I'm back" after enabling voice listening.
You can also change owner_name to your preferred greeting name.

Menu
- Say hello, enter a command, choose a voice, mute speech, or exit.
- Enable Listen for Hey [name] to use the microphone. Listening is off
  each time the app starts. English speech recognition requires a
  compatible installed Windows speech recognizer and a microphone.
- Available commands include time, date, and session status.

Icon
The custom icon is embedded in the application. To replace the tray icon,
place a valid .ico file named tray.ico beside Assistant.exe and restart.
Friday.ico is the supplied icon. Friday-icon.png is a preview.

The assistant greets you on startup, unlock, and resume while running.
For automatic sign-in startup, use a Windows Startup shortcut to
Assistant.exe if your device permits it.

Source
Assistant.cs and AssistantMenu.cs contain the application and menu code.
Build with .NET Framework csc.exe as a Windows app, referencing System,
System.Core, System.Drawing, System.Windows.Forms and System.Speech.
Embed Friday.ico as AssistantIcon.ico for the default tray icon.

This version compiled successfully. The desktop menu, audio and microphone
have not been tested on your desktop. An earlier build was blocked in the
available execution environment.
