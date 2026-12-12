# TriggerMint · DualSense profiles for Windows

**Tune L2 and R2 once. Let the game pick the preset.**

TriggerMint is a small, free Windows utility for adaptive trigger resistance on a DualSense. Give each game its own feel, preview it for 25 seconds and leave the app minimized. No account, additional driver, game mod or network client.

[**Download for Windows x64**](https://github.com/Yuryvinokurov/TriggerMint/releases/latest) · [Русская инструкция](#русская-инструкция) · [Test notes](TESTS.md) · [QA prompts](QA-RU.md) · [MIT](LICENSE)

![TriggerMint with a DualSense over USB and the Red Dead Redemption 2 preset](preview.png)

*The interface above was rendered with sample trigger travel values.*

## Get started

1. Download **TriggerMint-2.0.1-win-x64.zip** under Assets and extract it to a local folder. Close OfflinePad if running. Launch **TriggerMint.exe** as a standard user. Windows 10/11 x64 with .NET Framework 4.8 recommended.
2. Connect a standard DualSense with a USB data cable. Watch the L2 and R2 travel bars while pressing gently. **Test** previews the selected preset for 25 seconds. **Stop** or Esc in the window ends the preview early.
3. Choose **Auto** and minimize the window. Launch a game. The bottom row shows the detected game and applied preset. Exiting the last matching game releases resistance in Auto. **Manual** holds the selected preset. **Off** releases both triggers. Closing the utility normally releases its active effect.
4. For another game, use **+ New**, enter a unique name and pick the game’s actual Windows executable. Save, adjust resistance and use **Copy** for variants. **Set for Auto** picks the preferred preset for this executable. There is always one default per executable. Reset restores the sliders for the selected preset.

| Preset | Executable | L2 resistance | R2 resistance | R2 start zone |
| --- | --- | ---: | ---: | ---: |
| Red Dead Redemption 2 | RDR2.exe | 2 / 6 | 5 / 7 | 4 |
| HITMAN World of Assassination | HITMAN3.exe | 1 / 6 | 4 / 7 | 3 |
| New custom preset | You choose | 2 / 6 | 4 / 7 | 3 |

L2 adds resistance over part of the travel. R2 creates a pressure point. Higher start zones move it deeper. Zero strength releases that trigger. The travel bars show actual inputs, independent of the chosen resistance.

## Behavior and limits

- Auto checks exact executable names every 750 ms, ignoring case. Game language does not matter. If multiple games run, the focused game wins, then the previous match, then the earliest matching default in the list. Two games with the same executable name share a rule.
- The selected editor row can differ from the active game. Manual lasts only for this session. Off persists until you choose another mode. Shortcuts include Ctrl+N, Ctrl+F and the arrow keys on sliders.
- Resistance is fixed per preset. TriggerMint receives no in-game events, doesn't emulate an Xbox controller and doesn't change audio or Steam settings. Keep your existing button mapping. Native game effects or other controller tools can override a profile. Avoid running multiple trigger tools at once.
- A change sends one command per controller. There are no periodic refresh writes. Use the rescan button after a connection problem. If the controller clicks repeatedly, choose **Off**, close other trigger tools and disconnect if necessary.
- All detected compatible controllers share one profile. Each meter shows the maximum travel across devices. Standard DualSense USB was checked on hardware. Bluetooth and DualSense Edge are experimental.
- Settings live in `%LOCALAPPDATA%\TriggerMint\profiles.tsv` with a local backup. Only executable basenames are saved. The app has no updater, game injection, service or additional driver. To uninstall, close it and delete the extracted folder. Keep the settings folder if you want to retain your profiles.

## Build and verify

Run `build.cmd` from the extracted source tree on Windows x64. The output is `bin\TriggerMint.exe`. The build uses the Windows .NET Framework compiler without NuGet downloads. Run `build.cmd test` to compile and run the offline suite. Tests render sample screens in `bin`. The optional `build.cmd test --probe` attempts to read attached controllers. See [test notes](TESTS.md).

The executable is unsigned. Compare the SHA-256 from the release notes using PowerShell `Get-FileHash .\TriggerMint-2.0.1-win-x64.zip` or build from source. Keep Windows protection enabled.

## Русская инструкция

1. Распакуй архив из раздела [Releases](https://github.com/Yuryvinokurov/TriggerMint/releases). Запусти **TriggerMint.exe** без прав администратора. Закрой OfflinePad и другие утилиты для управления курками.
2. Подключи DualSense по USB. Выбери игру слева и нажми **Тест · 25 с**. Проверь L2 и R2. Нажми «Стоп» или Esc в окне, чтобы закончить раньше.
3. Выбери **Авто**, сверни окно и запусти игру. Внизу слева появится имя процесса, справа — действующий профиль. Название в редакторе может быть другим. После выхода из последней игры упор снимается. Режим **Вручную** включает выбранный вариант сразу. **Выкл.** снимает сопротивление.
4. Для своей игры нажми **+ Новый → Обзор**, выбери файл самой игры, дай пресету имя и сохрани. Ползунками настрой силу и точку упора. Изменения сохраняются автоматически. Кнопка **Копия** создаёт ещё один вариант. Кнопка **Для «Авто»** назначает выбранный вариант основным для игры.
5. Если звук повторяется без нажатий, нажми **Выкл.** и закрой другие программы, управляющие курками. При необходимости отключи геймпад. Если после переподключения программа его не видит, нажми ↻.

Сопротивление постоянно в пределах профиля. Программа не считывает события из игры. Она не меняет звук, файлы игр или раскладку кнопок. На нескольких геймпадах применяется один профиль. На устройстве проверено подключение стандартного DualSense по USB. Bluetooth и Edge пока экспериментальные.

Independent project. No affiliation with Sony, Rockstar Games or IO Interactive.
