## Windows startup fix / Исправление автозапуска

- The MSI now installs a per-user Startup shortcut. The bridge starts in the tray on sign-in and appears in **Task Manager → Startup apps**.
- MSI теперь создаёт ярлык автозагрузки текущего пользователя. Утилита запускается в трее при входе в Windows и отображается в **Task Manager → Startup apps**.
- Discord bindings and the saved toggle shortcut do not change. / Бинды Discord и сохранённое сочетание клавиш не меняются.

Extract the ZIP and install the MSI. The package is for Windows x64 and does not need a separate .NET runtime.