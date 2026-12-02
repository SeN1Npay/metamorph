# Галерея тем Metamorph

Эта папка — онлайн-галерея, которую показывает вкладка **«Галерея»** в Metamorph.
Приложение читает `gallery/index.json` из ветки `main` и устанавливает темы в один клик,
проверяя SHA-256 каждого файла.

## Как предложить свою тему

1. Создайте тему в редакторе Metamorph. Её файл лежит в `%APPDATA%\Metamorph\themes\<id>.json`.
2. Скопируйте его в `gallery/themes/<id>.json`. Имя файла = `id` темы (a-z, 0-9, дефис).
   Заполните `name`, `author` и `description` — они показываются в карточке галереи.
3. Тема с картинкой/видео на обоях, курсорами или звуками: экспортируйте её в Metamorph
   («Экспорт» → `.mmtheme`) и положите в `gallery/packages/<id>.mmtheme`.
4. Обновите индекс:
   ```
   powershell -ExecutionPolicy Bypass -File tools\build-gallery.ps1
   ```
5. Откройте pull request. CI проверит, что тема валидна, `id` не занят встроенной темой
   и `index.json` актуален.

## Формат index.json

```json
{
  "version": 1,
  "themes": [
    {
      "id": "night-owl",
      "name": "Night Owl",
      "author": "Metamorph",
      "description": "...",
      "url": "themes/night-owl.json",
      "sha256": "...",
      "preview": ["#011627", "#0B2942", "#82AAFF"]
    }
  ]
}
```

`url` — путь относительно `index.json` (или полный адрес): JSON-тема или пакет `.mmtheme`.
`index.json` генерируется скриптом — вручную его править не нужно.

Свою галерею можно держать где угодно: укажите адрес её `index.json` или локальный файл во вкладке «Галерея».