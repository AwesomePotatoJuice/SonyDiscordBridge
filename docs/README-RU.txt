Sony XM5 for Discord 1.5.1
==========================

Windows 11 x64 (Intel/AMD), настольный Discord и подключённые по Bluetooth Sony WH-1000XM5.
Отдельная установка .NET не нужна. Это независимая утилита, не продукт Sony или Discord.

Установка
1. Распакуй ZIP и запусти Sony-XM5-for-Discord-1.5.1-win-x64.msi.
   Установка для текущей учётной записи, с ярлыком в Start и автозапуском в трее.
   MSI не подписан: на некоторых ПК Windows может предупредить или запретить установку по политике.
2. Открой Sony XM5 for Discord через Start, если приложение ещё не запущено.
   В Discord: User Settings → Keybinds. Назначь F23 на Toggle Mute, F24 на Toggle Deafen.
   Кнопки Send F23/F24 in 5 sec помогут записать клавиши: нажми кнопку, переключись в Discord
   и начни Record Keybind до окончания отсчёта. После записи включи Enable gestures.
3. Свайп назад отправляет F23, вперёд — F24. Двойной тап управляет Play/Pause в плеере Windows. Один клик по иконке в трее открывает окно.
   Утилита не включает Hands-Free, не использует микрофон и не подключается к аккаунту Discord.
   Если Windows направляет медиакоманду другому плееру, приостанови его и попробуй снова.
   Чтобы вернуть Previous/Next плееру, нажми Disable gestures или выйди через Exit в трее.
   Кнопка Record toggle shortcut записывает глобальную клавишу, например Ctrl+Shift+F9.
   Она включает и отключает жесты даже из трея. Сочетание сохраняется после перезапуска;
   чтобы удалить его, открой запись ещё раз и нажми Clear.

Если на ПК есть моя прежняя тестовая сборка: закрой её через Exit перед установкой MSI.
Настройки биндов в Discord останутся. MSI заменит запись автозапуска, но не удалит старые файлы.

Удаление: Settings → Apps → Installed apps → Sony XM5 for Discord → Uninstall.
Отключение автозапуска: Task Manager → Startup apps → Sony XM5 for Discord → Disable.

Реализация
C# / .NET 10 / Windows Forms. Системный API Windows Media Transport Controls
передаёт команды Previous и Next. Win32 SendInput отправляет F23 и F24,
которые Discord связывает с двумя глобальными биндами. Никаких драйверов,
расширений Discord, сервиса Windows или AutoHotkey для работы не нужно.
