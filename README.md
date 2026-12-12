# Metamorph — райсинг Windows 10 как в Linux

**English:** [README.en.md](README.en.md)

[![CI](https://github.com/SeN1Npay/metamorph/actions/workflows/ci.yml/badge.svg)](https://github.com/SeN1Npay/metamorph/actions/workflows/ci.yml) [![Release](https://img.shields.io/github/v/release/SeN1Npay/metamorph)](https://github.com/SeN1Npay/metamorph/releases/latest)

Metamorph меняет внешний вид Windows 10 целиком, как «райсинг» в Linux (r/unixporn):
одна тема = палитра + обои (картинка, GIF или видео) + панель в стиле polybar + док как в macOS + «остров» с музыкой
+ панель задач + рамки окон +
тайлинг + курсоры + звуки + цвета Windows Terminal / VS Code / oh-my-posh. А ещё на рабочем столе живёт
чиби-маскот **Мета-тян** — помощница, которой можно командовать голосом, в чате и даже из Telegram. Всё обратимо: перед первым
применением сохраняется исходный вид, кнопка **«Вернуть исходный вид»** откатывает изменения.
Работает без прав администратора (только HKCU и Win32/DWM API).

Интерфейс на русском и английском (вкладка «Настройки» → «Язык интерфейса»).

### Что нового в 1.7.7 (1.7.8 — исправлено чёрное окно «Музыки»)

* **Аватарка исполнителя.** На странице исполнителя — его фото из Яндекс Музыки, а если фото нет — круг с инициалами
  в цвете темы (вместо эмодзи-микрофона). Инициалы и в «Моих исполнителях», поиске и на главной.
* **Новый логотип «Музыки»** — векторная нота на плашке в цвете темы, чёткая при любом масштабе.
* **Понятная ошибка**, если Яндекс Музыка ответила не тем, что ждали (капча, сбой): вместо технического текста — «попробуйте позже».
* **Меньше нагрузки:** ссылки на исполнителей не пересобираются на каждом тике мини-плеера, карточки и модуля панели.
* Для разработки: тесты интерфейса, контрактные тесты API Яндекса, проверка версий и Public-сборки в CI, исправленный `tools\release.ps1`.

В 1.7.6: имена исполнителей кликабельны во всём плеере — клик открывает страницу исполнителя.

История всех версий — в [CHANGELOG.md](CHANGELOG.md) и [релизах](https://github.com/SeN1Npay/metamorph/releases).

## Возможности

**Темы.** 20 встроенных тем (Catppuccin Mocha/Latte, Dracula, Gruvbox Dark/Light, Nord, Tokyo Night,
Rosé Pine, Everforest, Solarized Light, One Dark, Kanagawa, Synthwave '84, Aurora, Sakura, Matrix,
Cyberpunk, Ember, Deep Space, Autumn), «Удиви меня» — случайная тема, свои темы в JSON, визуальный редактор,
палитра из картинки (как pywal), импорт/экспорт base16 (`.yaml`), пакеты тем `.mmtheme` (тема + обои,
курсоры, звуки в одном zip), онлайн-галерея, расписание «день/ночь» (по времени или по восходу/закату).

**Панель (polybar).** Модули: `launcher`, `window`, `clock` (клик — календарь), `cpu`, `ram`, `disk`,
`battery`, `layout`, `uptime`, `tray`, `workspaces` (виртуальные рабочие столы), `media` (любой плеер
через SMTC), `volume` (колесо — громкость, клик — mute), `network`, `bluetooth`, `power` (меню питания),
`weather` (Open-Meteo, без ключа), `cava` (мини-визуализатор звука `▁▃▅▇`, клик — пауза),
`gpu` (загрузка видеокарты), `mic` (микрофон: уровень, mute по клику, точка — кто-то слушает),
`timer` (таймер/помодоро Меты: клик — старт/пауза, правый — меню), `screenshot` (✂ — снимок области),
`wallpaper` (клик — следующие обои, правый — пауза), `script:имя` (свой модуль из вывода команды).
Стили `solid`, `islands`, `powerline`; на основном мониторе или на всех.

**Док.** Закреплённые и запущенные приложения, увеличение/подъём при наведении, 4 поведения
(всегда виден, автоскрытие, уступает окнам, поверх окон), размытие подложки, живые превью окон,
стопки папок, недавние файлы в контекстном меню, значки прогресса/оверлея (при скрытой панели задач),
drag & drop, корзина, мультимонитор.

**Обои — картинки, GIF и видео.** Свой GIF, MP4/WebM/MOV/WMV или картинка за значками рабочего стола, на всех
мониторах (звук — только с основного). GIF и видео проигрываются в отдельном потоке и не мешают панелям; пауза, когда
экран закрыт развёрнутым/полноэкранным окном, и от батареи. Слайд-шоу из папки и смена по времени суток.

**Вкладка «Обои».** Большая зона «Перетащите сюда GIF, видео или картинку» и кнопка «Добавить…»; «Мои обои» —
плитки с превью (клик — поставить, ✕ — убрать, правый клик — показать в проводнике); вписывание (заполнить, вписать,
растянуть, по центру), звук и громкость видео, «Менять обои из „Моих обоев“ каждые N минут», «Не менять обои при смене
темы», видео из **Wallpaper Engine**, «Сохранить в тему», «Тема из обоев» (палитра по картинке).
`Metamorph.exe --wallpaper <файл|папка>`, `Ctrl+Alt+W` — следующие, `Ctrl+Alt+P` — пауза.

**Остров (как Dynamic Island).** «Пилюля» вверху экрана: в покое — часы (или точка, или скрыта); когда
играет музыка — обложка, название и прыгающие столбики; при наведении или клике разворачивается: большая
обложка, исполнитель, плеер-источник, прогресс трека, кнопки ⏮ ⏯ ⏭. На смене трека раскрывается на пару
секунд. Короткие «активности»: громкость (колесо над островом — громкость), раскладка, Caps Lock, зарядка и
низкий заряд, применённая тема, микрофон и камера (оранжевая и зелёная точки + имя приложения),
подключение и отключение сети, «Скопировано» (`clipboard`, включается в `activities`; показывается только тип и
размер, данные менеджеров паролей пропускаются), таймер и помодоро вместо часов (правый клик — пауза/отмена).
Плавные «пружинные» анимации, прячется в полноэкранных приложениях,
правый клик — меню. Включается галочкой «Остров» на вкладке «Темы» или в редакторе (секция «Остров»).

Как дотянуться до острова из игры или браузера: подведите курсор к верхней кромке экрана по центру — остров
выезжает даже поверх полноэкранного окна (`hotEdge`); `Ctrl+Alt+Space` — показать/развернуть из любого места;
`Metamorph.exe --island` и пункт «Показать остров» в трее. Смена трека и громкость показываются поверх
полноэкранных окон (`fullscreenActivities`). Клик по прогрессу — перемотка, клик по названию — открыть плеер.
Стиль `pill` (пилюля с отступом) или `notch` («чёлка», прилегает к верхнему краю).

**Мета-тян.** Чиби-маскот на рабочем столе: прозрачное окно поверх всех, клик проходит сквозь пустое место.
Гуляет по низу экрана, садится, потягивается, засыпает, если вас долго нет (и просыпается, когда вы вернулись),
танцует, когда играет музыка, радуется новой теме и обоям, пишет реплики в облачке (утро/вечер/ночь, подсказки).
Мышью: перетащить и бросить (отскакивает от краёв), клик — потыкать, клик по голове — погладить,
двойной клик — чат, правый клик — меню (помаши, потанцуй, подпрыгни, посиди, поспи, спрятать).
Прячется в играх и полноэкранном видео. Вкладка «Мета-тян»: имя, размер, цвета (из темы или свои),
болтливость, поведение. Вся анимация — свой векторный риг с пружинной физикой хвостиков (без сторонних движков).

**Помощник.** Чат с Метой (`Ctrl+Alt+A`, двойной клик, трей «Спросить Мету…»). Без интернета понимает команды
на русском и английском: «следующая тема», «тема Nord», «удиви меня», «обои сакура», «следующие обои»,
«громкость 30», «тише», «следующий трек», «что играет», «таймер на 10 минут», «помодоро», «который час»,
«открой блокнот», «найди котиков», «погода», «потанцуй», «пошути». Голос: ответы озвучиваются синтезом речи
Windows (тон выше — «чиби-голос»), кнопка 🎤 — голосовой ввод (распознавание Windows, экспериментально).
**Языковая модель** (необязательно): любой OpenAI-совместимый API — Ollama и LM Studio локально и бесплатно
(`http://localhost:11434/v1`, например `qwen2.5:7b`), OpenRouter/OpenAI по ключу; Мета отвечает в своём характере
и сама вызывает безопасные действия (тема, обои, громкость, музыка, таймер, открыть приложение/сайт).
Ключи хранятся зашифрованными (DPAPI).

**Telegram.** Создайте бота у @BotFather, вставьте токен на вкладке «Мета-тян», нажмите «Привязать» и отправьте
боту код — после этого Мета отвечает только вам: болтает, присылает «что играет», ставит таймер, меняет тему и
громкость (команды компьютеру можно выключить). Когда таймер закончился, а вас нет у компьютера, — пришлёт сообщение.
Работает, пока Metamorph запущен (long polling, без сервера).

**Надёжность.** Если приложение два раза подряд падает при запуске, следующий старт — в безопасном режиме
(без темы, обоев и маскота; то же — `--safe`). «Настройки» → «Диагностика» → «Собрать отчёт»: zip на рабочем
столе с журналом, настройками (ключи и токены скрыты) и сведениями о системе.

**Родная панель задач.** Обычная/автоскрытие/скрыта, значки по центру, прозрачность/размытие/акрил/тонировка,
скрытие поиска, «Представления задач», Кортаны, «Людей», «Новостей и интересов», маленькие значки, группировка.

**Окна и рабочий стол.** Рамка активного окна (цвет/градиент из палитры), горячие клавиши тайлинга
(половины, развернуть с отступами, центр, «мастер + стек»), интеграция с komorebi и GlazeWM (цвета и отступы
в их конфигах), лаунчер `Alt+Space` (приложения, окна, темы, команды `>`, калькулятор `=`, веб-поиск),
виджет рабочего стола в стиле conky, скрытие значков рабочего стола, обои: картинка, цвет, градиент,
слайд-шоу, по времени суток, видео (за значками рабочего стола, пауза при полноэкранных приложениях).

**Тема везде.** Windows Terminal (схема + схема по умолчанию), VS Code (`workbench.colorCustomizations`),
oh-my-posh (тема + блок в профиле PowerShell), курсоры в цветах палитры (генерируются `.cur`) или свои,
звуковая схема: без звуков или своя папка `.wav`.

**Релиз.** Установка для текущего пользователя (из приложения или установщиком Inno Setup), запись в
«Приложения и возможности», ассоциация `.mmtheme`, автообновление из GitHub Releases с проверкой SHA-256.

## Запуск

1. Скачайте установщик `Metamorph-Setup-<версия>.exe` со страницы [последнего релиза](https://github.com/SeN1Npay/metamorph/releases/latest)
   (.NET устанавливать не нужно). Портативный вариант — архив `Metamorph-<версия>-standalone-win-x64.zip`.
2. Запустите `Metamorph.exe`, выберите тему, нажмите **«Применить тему»**.
3. Если панель задач или рамки окон не перекрасились сразу — **«Перезапустить Проводник»**.
4. Откат — **«Вернуть исходный вид»** (в окне или в меню трея). Чтобы установить в систему —
   «Настройки» → «Установить для текущего пользователя».

Требования: Windows 10 1809+ (x64). Модули media/network/bluetooth используют WinRT API.

### Обновление

Metamorph сам проверяет релизы на GitHub (при запуске, не чаще раза в сутки, или кнопкой «Настройки» → «Проверить сейчас»).
Установленная копия обновляется установщиком, портативная — архивом; оба файла проверяются по SHA-256 из `SHA256SUMS.txt`.

**Версии 1.6.0–1.6.2** сами обновления не найдут: в них репозиторий по умолчанию пустой. Поставьте один раз
[установщик последней версии](https://github.com/SeN1Npay/metamorph/releases/latest) или впишите `SeN1Npay/metamorph`
в «Настройки» → «Обновления» → «Репозиторий». Дальше обновления будут приходить сами.

История изменений — в [CHANGELOG.md](CHANGELOG.md).

### Горячие клавиши (по умолчанию, меняются в «Настройках»)

| Действие | Сочетание |
|---|---|
| Лаунчер | `Alt+Space` |
| Показать/скрыть док / панель | `Ctrl+Alt+D` / `Ctrl+Alt+B` |
| Следующая тема / день-ночь | `Ctrl+Alt+T` / `Ctrl+Alt+N` |
| Удиви меня (случайная тема) | `Ctrl+Alt+R` |
| Окно Metamorph | `Ctrl+Alt+M` |
| Показать остров | `Ctrl+Alt+Space` |
| Следующие обои / пауза GIF/видео-обоев | `Ctrl+Alt+W` / `Ctrl+Alt+P` |
| Помощник Мета (чат с маскотом) | `Ctrl+Alt+A` |
| Окно: левая/правая/верхняя/нижняя половина | `Win+Alt+←/→/↑/↓` |
| Окно: развернуть с отступами / по центру | `Win+Alt+F` / `Win+Alt+C` |
| Разложить все окна (мастер + стек) | `Win+Alt+Enter` |

Оконные сочетания работают, если в теме `windows.tiling.hotkeys: true`.

### Командная строка

```
Metamorph.exe --apply nord          # применить тему по id
Metamorph.exe --restore             # вернуть исходный вид
Metamorph.exe --minimized           # запуск в трее (используется автозапуском)
Metamorph.exe --exit                # закрыть запущенный экземпляр
Metamorph.exe --launcher            # открыть лаунчер
Metamorph.exe --island              # показать/развернуть остров
Metamorph.exe --wallpaper cat.gif   # поставить обои: файл (картинка, GIF, видео), папка (слайд-шоу) или theme
Metamorph.exe --assistant           # открыть чат с Метой
Metamorph.exe --safe                # безопасный режим: без темы, обоев и маскота
Metamorph.exe --import file.mmtheme # импорт темы (.mmtheme, base16 .yaml или .json); то же — двойной клик по .mmtheme
Metamorph.exe --install             # установить в %LocalAppData%\Programs\Metamorph
Metamorph.exe --uninstall [--quiet] [--purge] [--keep-files]
                                    # вернуть исходный вид и удалить; --purge — вместе с темами и настройками
```

## Формат темы

Все блоки, кроме `id`, `name` и `palette`, необязательны. Пути — абсолютные или относительно JSON-файла темы.

```jsonc
{
  "id": "my-rice", "name": "My Rice", "description": "", "author": "", "mode": "dark",   // dark | light
  "palette": { "background": "#1E1E2E", "surface": "#313244", "foreground": "#CDD6F4", "muted": "#6C7086",
               "accent": "#CBA6F7", "accent2": "#89B4FA", "red": "#F38BA8", "green": "#A6E3A1", "yellow": "#F9E2AF" },
  "wallpaper": {
    "kind": "gradient",              // keep | image | solid | gradient | slideshow | timeOfDay | video
    "path": "wallpapers/my.gif",     // image (в т. ч. GIF — анимируется) или video (mp4, webm, mov, wmv…)
    "from": "#11111B", "to": "#313244", "direction": "radial", "style": "fill",   // fill | fit | stretch | center
    "folder": "wallpapers/set", "intervalMinutes": 30, "shuffle": true,        // slideshow
    "schedule": [ { "at": "07:00", "path": "day.jpg" }, { "at": "20:00", "from": "#000", "to": "#223" } ], // timeOfDay
    "muted": true                    // video
                                     // старый kind "live" (сцены до 1.3) открывается как градиент из палитры
  },
  "system": { "transparency": true, "accentOnTaskbar": true, "accentOnTitleBars": true },
  "taskbar": { "mode": "hidden",     // normal | autoHide | hidden
               "centerIcons": false, "style": "default", "opacity": 0.55, // default | transparent | blur | acrylic | tinted
               "hideSearch": true, "hideTaskView": true, "hideCortana": true, "hidePeople": true, "hideNews": true,
               "smallIcons": false, "grouping": "always" },  // null — не менять; always | whenFull | never
  "bar": { "enabled": true, "position": "top", "height": 28, "opacity": 0.85, "blur": true,
           "style": "islands",       // solid | islands | powerline
           "screens": "primary",     // primary | all
           "fontFamily": "JetBrains Mono, Cascadia Mono, Consolas", "fontSize": 13, "clockFormat": "ddd dd MMM  HH:mm",
           "left": ["launcher", "workspaces", "window"], "center": ["clock"],
           "right": ["media", "volume", "network", "weather", "script:vpn", "tray", "power"],
           "weather": { "city": "Berlin", "latitude": null, "longitude": null, "fahrenheit": false },
           "scripts": [ { "name": "vpn", "command": "powershell -NoProfile -Command \"(Get-VpnConnection).ConnectionStatus\"",
                          "label": "VPN", "intervalSeconds": 30, "onClick": "ms-settings:network-vpn" } ] },
  "dock": { "enabled": true, "position": "bottom", "behavior": "dodgeWindows", "style": "glass", "iconSize": 48,
            "hoverEffect": "magnify", "magnification": 1.8, "magnifyRange": 2.5, "spacing": 8, "padding": 9, "margin": 8,
            "cornerRadius": 18, "opacity": 0.78, "background": null, "borderColor": null, "indicator": "dot",
            "bounceOnLaunch": true, "bounceOnAttention": true, "showLabels": true, "showAppsButton": true,
            "showTrash": true, "showRunningApps": true, "animationSpeed": 1.0,
            "screens": "primary", "blur": true, "previews": true, "showRecentFiles": true, "showBadges": true },
  "island": { "enabled": true, "screens": "primary", "overBar": false, "offset": 6, "height": 34, "width": 250,
              "expandedWidth": 400, "idle": "clock",   // clock | dot | hidden
              "background": null, "opacity": 0.96, "albumArt": true, "visualizer": true, "expandOnHover": true,
              "trackPopupSeconds": 3,
              "activities": ["volume", "layout", "capslock", "battery", "theme", "privacy", "network"], // + "clipboard"
              "animationSpeed": 1.0, "hideInFullscreen": true, "clockFormat": "HH:mm",
              "hotEdge": true, "fullscreenActivities": true, "style": "pill" },   // pill | notch
  "windows": {
    "activeBorder": { "enabled": true, "width": 3, "color": null, "gradient": true, "radius": 8 },
    "tiling": { "hotkeys": true, "gaps": 8, "masterRatio": 0.55, "engine": "none", "startEngine": false } // none | komorebi | glazeWM
  },
  "desktop": { "hideIcons": null,
               "widget": { "enabled": true, "corner": "topRight", "scale": 1.0, "opacity": 0.0, "fontFamily": null,
                           "modules": ["clock", "date", "cpu", "ram", "disk", "network", "uptime", "battery", "weather", "media", "hostname"] } },
  "apps": { "windowsTerminal": true, "vsCode": false, "ohMyPosh": false },
  "cursors": { "style": "accent", "size": 32, "path": null },   // keep | accent | custom (папка с Arrow.cur, Hand.cur…)
  "sounds": { "scheme": "silent", "path": null }               // keep | silent | custom (папка с SystemAsterisk.wav…)
}
```

Темы из 0.1/0.2 открываются без изменений: новые блоки получают значения по умолчанию.
Закрепления дока общие для всех тем — `%AppData%\Metamorph\dock.json` (удалите, чтобы заново импортировать с панели задач).

### Пакеты, base16 и галерея

* `.mmtheme` — zip с `theme.json` и папкой `assets/` (обои, слайд-шоу, курсоры, звуки). Экспорт — в «Редакторе».
* base16 — YAML со `scheme`, `author`, `base00…base0F`; импорт/экспорт в «Редакторе» или `--import`.
* Галерея — `index.json`: `{ "version": 1, "themes": [ { "id", "name", "author", "description", "url": "themes/x.mmtheme", "sha256", "preview": ["#..."] } ] }`.
  По умолчанию берётся `gallery/index.json` из репозитория обновлений; адрес можно задать во вкладке «Галерея» (в том числе локальный файл).
  Пример — папка [`gallery/`](gallery/).

### Настройки приложения

`%AppData%\Metamorph\settings.json` (редактируется во вкладках «Настройки», «Обои» и «Мета-тян»): язык, горячие клавиши,
лаунчер (адрес веб-поиска с `{0}`), расписание день/ночь, репозиторий обновлений `owner/repo`, адрес галереи,
`wallpaper` (выбранные обои поверх темы, смена по таймеру), `mascot` (enabled, name, scale, themeColors, hair/eyes/outfit,
walk, dance, speech, chattiness, sleep, hideInFullscreen), `assistant` (speakReplies, voice, voicePitch, voiceRate,
voiceInput, `llm` — endpoint, model, persona, temperature; `telegram` — enabled, ownerId, allowCommands; ключи и токены —
только в зашифрованном виде).

## Сборка из исходников

Исходники в `src/` восстановлены из сборки 1.3 (декомпиляция ILSpy + ручная чистка) и собираются .NET 8 SDK на Windows,
Linux или macOS (`EnableWindowsTargeting`). Исходный XAML утерян: скомпилированный BAML лежит в
`src/Metamorph.App/Baml/` и при сборке упаковывается обратно в `Metamorph.g.resources`. Поэтому интерфейс меняется в C#.
Тесты ядра (`tests/Metamorph.Tests`, xUnit) написаны заново и запускаются на любой ОС; дымовые тесты интерфейса
(`tests/Metamorph.UiTests`: XAML-шаблоны и элементы плеера, без показа окон) — только на Windows. `build.ps1` и установщик не восстановлены.

```bash
./build.sh            # Release-сборка
./build.sh test       # тесты ядра
./build.sh publish    # single-file Metamorph.exe (нужен .NET 8 Desktop Runtime) + zip в artifacts/dist
```

## Структура

```
src/Metamorph.Core     — модели тем и валидация, цвета (HSL, контраст, палитра из картинки), base16, .mmtheme,
                         обои (генерация, слайд-шоу, по времени), реестр/Win32/DWM, бэкап и откат, курсоры (.cur),
                         звуки, Windows Terminal/VS Code/oh-my-posh, komorebi/GlazeWM, тайлинг, лаунчер (fuzzy, калькулятор),
                         погода, расписание, обновления, галерея, установка, локализация, спектр звука (FFT),
                         библиотека обоев, импорт Wallpaper Engine, маскот (риг, аниматор, поведение), помощник
                         (разбор команд, таймер, LLM-клиент, Telegram Bot API), диагностика, журнал событий (EventTrace,
                         LoopBreaker)
src/Metamorph.App      — WPF: главное окно (Темы, Обои, Мета-тян, Редактор, Галерея, Настройки), панель, док, остров,
                         лаунчер, виджет, GIF/видео-обои (свой поток), визуализатор (WASAPI loopback), рамка окна, маскот,
                         чат, голос (SpeechSynthesis/SpeechRecognition), Telegram, трей, горячие клавиши, IPC,
                         AppBarHost (регистрация панелей без циклов)
tests/Metamorph.Tests  — xUnit-тесты ядра (в том числе контрактные тесты API Яндекс Музыки без сети)
tests/Metamorph.UiTests — дымовые тесты интерфейса (WPF, Windows)
themes/                — встроенные темы       gallery/ — пример онлайн-галереи
installer/             — Inno Setup            tools/   — генератор английского словаря, MascotPreview (кадры маскота в SVG)
```

## Файлы пользователя

`%AppData%\Metamorph\` — `themes\` (свои темы и распакованные пакеты), `wallpapers\` (`library\` — «Мои обои»), `backup\` (исходные настройки),
`settings.json`, `state.json`, `dock.json`, `cursors\`, `downloads\`, `updates\`, `metamorph.log` (+ `metamorph.old.log`),
`startup.guard` (счётчик неудачных запусков для безопасного режима).
Изменённые файлы других программ сохраняются рядом с копией `*.metamorph.bak`.

## Известные ограничения

* Сборка проверена компиляцией и тестами ядра; на конкретных конфигурациях Windows возможны отличия поведения.
* Исполняемые файлы не подписаны (нужен сертификат подписи кода) — SmartScreen может предупредить при первом запуске.
* Автообновление и галерея по умолчанию берутся из репозитория проекта (`SeN1Npay/metamorph`); свой `owner/repo` можно указать в настройках.
* Темы `.msstyles` и моды Windhawk не поддерживаются — только штатные механизмы Windows.
* Видеообои требуют Media Feature Pack на редакциях N.
* Визуализатор слышит общий системный звук устройства по умолчанию (WASAPI loopback), а не отдельный плеер;
  обложка и кнопки острова работают с плеерами, которые поддерживают системные медиа-элементы (SMTC).
* GIF и видео на обоях декодируются Windows (WPF/Media Foundation): очень большие GIF (4K, сотни кадров) занимают много памяти —
  лучше взять MP4.
* Ключ «Новостей и интересов» на некоторых сборках защищён политикой — тогда пункт пропускается.
* При записи настроек Windows Terminal и VS Code комментарии в JSON не сохраняются (копия — `*.metamorph.bak`).
* Бейджи дока (прогресс/оверлей) доступны, когда родная панель задач скрыта.
* Переключение Bluetooth может потребовать разрешения Windows.
* Мгновенная перекраска рамок окон использует недокументированный `DwmSetColorizationParameters`; если он недоступен,
  цвет применится после перезапуска Проводника. В режиме «Скрыта» панель задач возвращается при выходе из Metamorph.
* Модуль `tray` работает рядом с Проводником (как RetroBar); если значок не реагирует — перезапустите Проводник.
* Голос Меты — синтез речи Windows: русский голос нужен в системе (Параметры → Время и язык → Речь). Голосовой ввод
  использует распознавание Windows и требует «Распознавание голоса в сети» и доступ к микрофону для классических приложений.
* Без языковой модели Мета понимает только команды из списка; свободный разговор — с Ollama/LM Studio или облачным API.
  Языковая модель может ошибаться — действия ограничены безопасным набором (без удаления файлов и запуска команд).
* Telegram-бот работает, только пока Metamorph запущен и есть интернет; бот отвечает только привязанному владельцу.
* Из Wallpaper Engine переносятся видеообои; сцены и веб-обои — только их превью (GIF или картинка), без интерактива.
* Индикаторы микрофона/камеры читают журнал доступа Windows (CapabilityAccessManager) — приложения, обходящие
  его (драйверы, некоторые старые программы), не видны.

## Сторонние компоненты

* [ManagedShell](https://github.com/cairoshell/ManagedShell) — область уведомлений для модуля `tray` и бейджи дока.
  Лицензия Apache-2.0, см. `THIRD-PARTY-NOTICES.txt`.
* [NAudio](https://github.com/naudio/NAudio) (NAudio.Wasapi) — захват системного звука для визуализатора. Лицензия MIT.
* Погода — [Open-Meteo](https://open-meteo.com/) (CC BY 4.0).
"# metamorph"
## Установщик: две редакции

| Редакция | Для кого | Что внутри | Файл |
|---|---|---|---|
| **Full** | только для автора | собирается локально из закрытых исходников, в репозитории их нет | — |
| **Public** | для всех | все функции Metamorph | `Metamorph-Setup-<версия>.exe` |

```
build-installer.cmd full     :: только Full
build-installer.cmd public   :: только Public
build-installer.cmd all      :: обе
build-installer.cmd          :: спросит
```

- Версия берётся из `<Version>` в `src/Metamorph.App/Metamorph.App.csproj` — в `.iss` менять не нужно.
- Редакция задаётся свойством MSBuild `Edition` (`-p:Edition=Public`), см. `Directory.Build.props` / `Directory.Build.targets`.
  Закрытая часть (только для автора) в публичном репозитории отсутствует; без неё собирается только Public.
- Скрипт сам проверяет, что в Public нет закрытого кода, иначе установщик не собирается.
- Обе редакции — одно приложение (один AppId): установка одной заменяет другую, настройки в `%AppData%\Metamorph` сохраняются.
- Запущенный Metamorph скрипт не закрывает — его закроет сам установщик.
## Выпуск новой версии (GitHub Actions)

- **CI** (`.github/workflows/ci.yml`): на каждый push в `main` и pull request — проверка версий (`tools/check-versions.ps1`), тесты ядра и интерфейса,
  сборка и publish Public без папки закрытых модулей и проверка, что в DLL/PDB нет закрытого кода.
- **Release** (`.github/workflows/release.yml`): на тег `v*.*.*` — тесты, Public-установщик, SHA-256 и публикация в Releases. Тег обязан совпадать с `<Version>` в csproj.
  Ручной запуск (Actions → Release → Run workflow) — пробная сборка: установщик только в артефактах, без релиза.
- Full-установщик в облаке не собирается и не публикуется — только локально: `build-installer.cmd full`.

Выпустить версию одной командой (меняет версию во всех файлах, коммит, тег, push):

```
powershell -ExecutionPolicy Bypass -File tools\release.ps1 1.7.7
```

Перед этим закоммитьте все изменения и положите заметки к релизу в `docs/release-notes/v1.7.7.md` — без них скрипт не запустится.
Скрипт гоняет тесты ядра и интерфейса, ставит версию во все файлы (csproj, AssemblyInfo, app.manifest, .iss, build-installer.cmd)
и сверяет их `tools\check-versions.ps1`.
## Галерея тем

Вкладка «Галерея» сразу показывает темы из папки [`gallery/`](gallery/) этого репозитория — установка в один клик,
с проверкой SHA-256. Новую тему можно предложить через pull request — инструкция в [`gallery/README.md`](gallery/README.md).
После правок в `gallery/themes` обновите индекс: `powershell -ExecutionPolicy Bypass -File tools\build-gallery.ps1` (CI проверяет, что он актуален).