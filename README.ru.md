# Sony XM5 for Discord

[English](README.md)

Утилита для Windows, которая привязывает жесты Sony WH-1000XM5 к Discord, не переводя наушники в режим Hands-Free.

| Жест | Действие |
| --- | --- |
| Свайп назад | **Toggle Mute** в Discord (F23) |
| Свайп вперёд | **Toggle Deafen** в Discord (F24) |
| Двойной тап | Play/Pause в активном плеере Windows |

Кнопка **Record toggle shortcut** позволяет записать глобальное сочетание для включения и отключения жестов, например `Ctrl+Shift+F9`. Оно работает из трея и сохраняется после перезапуска.

## Установка

1. Скачай ZIP для Windows x64 из [Releases](https://github.com/AwesomePotatoJuice/SonyDiscordBridge/releases), распакуй и запусти MSI. Установщик не подписан. Он ставит утилиту для текущей учётки, добавляет ярлыки в **Start** и в папку автозагрузки текущего пользователя. При входе утилита запускается в трее. Управление: **Task Manager → Startup apps → Sony XM5 for Discord**. Проверенная платформа — Windows 11 x64. Отдельно ставить .NET не нужно.
2. В настольном Discord открой **User Settings → Keybinds**. Назначь F23 на **Toggle Mute**, F24 — на **Toggle Deafen**. Чтобы записать эти клавиши, нажми в утилите **Send F23 in 5 sec** или **Send F24 in 5 sec**, переключись в Discord и нажми **Record Keybind** до конца отсчёта.
3. Нажми **Enable gestures**. Окно открывается кликом по иконке в трее. **Disable gestures** возвращает управление переключением треков плееру, **Exit** завершает утилиту.

## Сборка из исходников

Нужны Windows x64, [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) и доступ к NuGet для первой сборки. WiX подтягивается как зависимость, отдельно его устанавливать не надо.

```powershell
git clone https://github.com/AwesomePotatoJuice/SonyDiscordBridge.git
cd SonyDiscordBridge
.\build.cmd
```

Скрипт запускает `dotnet msbuild build.proj -t:Package -m:1`: собирает автономный EXE, проверяет запуск и упаковывает MSI, инструкцию и SHA-256. EXE лежит в `artifacts/payload/`, ZIP — в `artifacts/`. Для обычной сборки без установщика: `dotnet build SonyDiscord.slnx`.

## Как это работает

C#, .NET 10 и Windows Forms. Утилита получает медиакоманды через System Media Transport Controls. Next и Previous отправляют клавиши Windows, а Play/Pause передаётся плееру. Утилита не использует аккаунт Discord и не включает микрофон. AutoHotkey и драйверы не нужны.

Это независимая утилита, не связанная с Sony или Discord. См. [LICENSE](LICENSE).
