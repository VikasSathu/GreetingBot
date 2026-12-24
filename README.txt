Friday Desktop with waves

Open Assistant.exe from a permanent folder once your computer permits it.
Right-click the assistant icon near the clock.

Start at Windows sign-in
Select "Start at Windows sign-in". A check mark means the shortcut for
this copy is enabled. Select it again to remove that shortcut.
Move the folder only after disabling startup, then enable it again
from the new location. Startup runs after you sign in.

Wave display
A small animated panel appears at the bottom right of the primary screen.
It shows Speaking, Listening, or Standby. It is designed to let clicks
pass through. Use "Show wave display" in the tray menu to hide it.
You can also set show_waves=false in properties.ini and restart.

Voice
"Choose voice" selects an installed Windows voice. "Listen for Hey Friday"
enables microphone recognition for the current session. Listening starts
off each time the app opens. Change assistant_name in properties.ini to
rename the assistant and its wake phrase. Restart after editing the file.

Build
Exit the assistant, edit the .cs files, and double-click Build.bat.
Keep Assistant.cs, AssistantMenu.cs, AssistantDisplay.cs, AssistantApps.cs, and Friday.ico
together. The build uses the Windows .NET Framework compiler.

The source compiles successfully. The desktop display, microphone,
and startup shortcut have not been tested in your desktop session.
An earlier executable was blocked in the available execution environment.

Voice app commands
Enable Listen for Hey Friday from the tray menu. Say "Hey Friday", wait
for the reply, then say "open notepad" or "close notepad" within 15 seconds.
You can also say "Hey Friday open notepad" in one phrase.
Say "Hey Friday what can you do" to hear the configured app names.

Edit apps.ini to change the available apps. Each line contains a spoken
name, an executable name or full path, and the process name without .exe,
for example notepad=notepad.exe|notepad. Restart after editing.
Closing sends a normal window-close request. Apps may show a save prompt
or decline the request. Calculator process names can vary by Windows version.

The input wave follows recent microphone audio levels, with a noise floor.
It is a visual approximation of loudness. No raw microphone audio is saved.
