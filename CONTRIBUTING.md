# Как помочь проекту

## Сборка и тесты
- Нужен .NET 8 SDK (Windows 10/11 x64).
- `dotnet build src\Metamorph.App\Metamorph.App.csproj -c Release -p:Edition=Public`
- `dotnet test tests\Metamorph.Tests\Metamorph.Tests.csproj -c Release`
- Установщик: `build-installer.cmd public` (нужен Inno Setup 6/7).

## Стиль кода
- Табы, file-scoped namespaces, `#nullable` как в соседних файлах.
- Строки интерфейса — через `Loc.T` / `Loc.F`, английский перевод — в `Metamorph.Core.Localization/En.cs`.
- Ошибки — `try/catch` + `Log.Warn`/`Log.Error`; ожидаемые сбои сети — `Log.Warn`.
- Закрытая часть Metamorph в этом репозитории отсутствует; собирайте и проверяйте редакцию Public.
- Логику, которую можно проверить без окон, выносите в `Metamorph.Core` и покрывайте тестами.

## Темы для галереи
1. Положите тему в `gallery/themes/<id>.json`.
2. Выполните `powershell -ExecutionPolicy Bypass -File tools\build-gallery.ps1` (обновит `gallery/index.json`).
3. Откройте pull request — CI проверит тему и индекс. Подробнее — `gallery/README.md`.

## Выпуск версии (для мейнтейнера)
1. `docs/release-notes/v<версия>.md` — заметки к релизу (обязательно).
2. `powershell -ExecutionPolicy Bypass -File tools\release.ps1 <версия>` — тесты, версия во всех файлах, коммит, тег, push.
3. GitHub Actions соберёт Public-установщик, zip, `SHA256SUMS.txt` и опубликует релиз.
