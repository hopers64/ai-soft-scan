# AI Soft Scan 1.2.0

Настольное Windows-приложение для сканирования документов на МФУ **Kayocera (Kyocera) MA2001w** через USB и WIA 2.0. Версия 1.2.0 — это **редизайн интерфейса** и готовый выпуск для автоматического обновления с 1.1.0.

**Разработано и проверено. Колычев А.А. · AI Soft**

![AI Soft Scan 1.2.0 — основной экран](<artifacts/02-document.png>)

> Снимки экрана и диалогов сделаны UI-стендом в демонстрационном режиме на синтетических страницах. Экран `01-empty-scanner.png` и `06-diagnostics-real.png` отражают фактическое состояние среды сборки, где WIA вернул отказ доступа.

## Что нового в 1.2.0

- **Светлая документная тема** вместо тёмной «студийной»: белые поверхности, нейтральный серый фон `#F3F4F6`, один сдержанный синий акцент `#1C5AA6`.
- **Спокойная типографика:** Segoe UI, заголовок раздела 21 px, панели 15.5 px, основной текст 13–14 px, аккуратные подписи групп.
- **Меньше декора:** радиусы 4–12 px вместо 10–22 px, тонкие границы, без янтарных градиентов, свечений, «промо»-слогана SCAN STUDIO и крупных теней.
- **Переработаны:** главное окно и боковая навигация, экран сканера, панель параметров, лента страниц, предпросмотр с кадрированием, прогресс, диагностика, «О программе», диалоги сохранения и обновлений, тосты, установщик, светлая системная строка заголовка.
- **Новая иконка:** синий знак с белой рамкой сканирования; обновлены PNG и многоразмерный ICO.
- **Функции сохранены:** все режимы сканирования, поворот, кадрирование, PDF/JPG/PNG, автообновление, откат.

Исследование конкурентов (NAPS2, VueScan, ScanSnap Home), бриф и дизайн-токены: [`docs/design-direction.md`](docs/design-direction.md). Подробный отчёт: [`report/REPORT-1.2.0.md`](report/REPORT-1.2.0.md).

## Установка

1. Запустите **`AI-Soft-Scan-Setup-1.2.0.exe`**.
2. Выберите вариант:
   - **«Для всех пользователей»** (по умолчанию) — `C:\Program Files\AISoftScan`, общие ярлыки, запись в «Приложениях и возможностях» для всех пользователей. Windows запросит права администратора (UAC).
   - **«Только для меня»** — `%LOCALAPPDATA%\Programs\AISoftScan`, без прав администратора, ярлыки и запись только для текущего пользователя.
3. При необходимости измените папку вручную или кнопкой **«Обзор…»**.
4. Нажмите **«Установить»**. Установщик кладёт приложение, агент обновлений, деинсталлятор, копию установщика для отката, создаёт ярлыки и при желании запускает программу.
5. Подключите МФУ MA2001w по USB; драйвер Kyocera должен быть установлен.

Требования: Windows 10/11 x64, .NET Framework 4.8. Приложение не содержит телеметрии; сеть используется только для фоновой проверки обновлений.

Установщик поддерживает `/VERYSILENT`, `/SUPPRESSMSGBOXES`, `/NORESTART`, `/DIR=...`, `/ALLUSERS=1`, `/LOG=...`, `/UNINSTALL`, `/UPDATE=1`. Автообновление сохраняет область установки: для Program Files установщик обновления запрашивает UAC, для «Только для меня» обновление идёт без повышения прав. Удаление выполняется через `unins000.exe` или «Приложения и возможности»; настройки, журналы и сканы сохраняются.

## Обновление 1.1.0 → 1.2.0 и проверка

Полный комплект `AI-Soft-Scan-1.2.0-portable.zip` содержит:

- `AI-Soft-Scan-Setup-1.2.0.exe` — новая версия с редизайном;
- `baseline\AI-Soft-Scan-Setup-1.1.0.exe` — сохранённый прошлый выпуск для демонстрации перехода;
- `DemoUpdate.cmd`, `Tools\AISoftScan.DemoFeed.exe`, `demo-feed\` — локальный подписанный канал, предлагающий **1.2.0** установленной **1.1.0**.

**Порядок проверки:**

1. Если 1.1.0 ещё не установлена — установите `baseline\AI-Soft-Scan-Setup-1.1.0.exe`. Если уже установлена — просто закройте приложение.
2. Запустите `DemoUpdate.cmd` из корня распакованного комплекта. Он стартует канал `http://127.0.0.1:8787/stable/` (только loopback) и открывает установленный `AI Soft Scan` с переменной `AISOFT_SCAN_UPDATE_FEED`.
3. Старая тёмная версия 1.1.0 через 1–2 секунды покажет **«Доступна версия 1.2.0»** и четыре пункта о новом интерфейсе.
4. Нажмите **«Обновить»** → скачается `AI-Soft-Scan-Setup-1.2.0.exe` (549 376 байт), проверится SHA-256, плашка станет «готово к установке».
5. Нажмите **«Перезапустить и установить»**. Приложение закроется, установщик обновит файлы, агент проверит health-файл, запустится уже светлая версия 1.2.0 с уведомлением об успехе. Настройки и ярлыки сохранятся.

`DemoUpdate.cmd` ищет установленное приложение в `%ProgramFiles%\AISoftScan`, `%LOCALAPPDATA%\Programs\AISoftScan` и рядом с собой. Для нестандартной папки: `DemoUpdate.cmd "D:\Apps\AISoftScan\AI Soft Scan.exe"`.

Если 1.2.0 уже установлена, приложение считает канал актуальным (для 1.2.0 обновлений нет) — это ожидаемо.

### Состояние подписанного канала stable

- версия манифеста: **1.2.0**, канал `stable`, `minSupportedVersion = 1.1.0`;
- установщик: `release/demo-feed/releases/1.2.0/AI-Soft-Scan-Setup-1.2.0.exe`;
- SHA-256 установщика: `f6c5176aef951b2fddbec0abe4966e95e587dc4c4877adab82dd8eeef689e0be`;
- подпись: `channel.json.sig`, RSA-3072 / SHA-256 по точным байтам `channel.json`;
- выпуск подписан тем же ключом; открытый ключ встроен в приложение, отпечаток `0508d8fb89c6d74d3c52642b454d83b06d8e3a02d97c463221c51be76fd2dfd5`.

Актуальные SHA-256 установщика и итогового ZIP — в `release/release-info.txt`.

## Возможности сканирования

| Блок | Возможности |
|---|---|
| Сканирование | WIA 2.0, USB, 200 / 300 / 400 / 600 dpi, цветное / оттенки серого / чёрно-белое, A4 / A5 / A6 / Letter |
| Ориентация | Книжная — обычное положение. Альбомная — лист боком, приложение сканирует портретную область сенсора и разворачивает результат на 90° |
| Предпросмотр | Быстрый снимок 200 dpi, рамка кадрирования с 8 маркерами, перемещение области, размеры в миллиметрах; захват только выделенной области |
| Документ | Многостраничность, миниатюры, поворот ±90°, перемещение, удаление с возвратом |
| Просмотр | Вписывание в окно, масштаб 5–400%, `Ctrl + колесо`, панорамирование |
| Сохранение | Многостраничный PDF со смешанными ориентациями, JPG (качество 92), PNG без потерь; весь документ или текущая страница |
| Надёжность | Временные `.part`-файлы, отмена сканирования и экспорта, журнал, защита от закрытия с несохранёнными страницами, безопасные fallback-записи |
| Диагностика | WIA и PnP MA2001w, очереди печати и состояние принтера, Spooler / WIA, `usbscan.sys`, кнопка исправления Code 39 со встроенным проверенным скриптом и UAC |
| О программе | «Разработано и проверено. Колычев А.А. · AI Soft» |

### Горячие клавиши

| Клавиши | Действие |
|---|---|
| `Ctrl+Enter` | Сканировать документ |
| `F5` | Предпросмотр области / повторить проверку оборудования |
| `Ctrl+S` | Сохранить документ |
| `Esc` | Отменить сканирование / закрыть предпросмотр / отмена сохранения / закрыть «О программе» |
| `Delete` | Удалить выбранную страницу (есть возврат) |
| `PageUp` / `PageDown` | Предыдущая / следующая страница |
| `Ctrl +` / `Ctrl −` / `Ctrl+0` | Масштаб / вписать в окно |
| `Ctrl + колесо мыши` | Плавное изменение масштаба |

## Архитектура обновлений

- **`AI Soft Scan.exe`** — приложение: `UpdateService`, плашка, окно «Обновления», health-сигнал, подготовка состояния.
- **`AISoftScan.Updater.exe`** — внешний агент: ждёт закрытия приложения, проверяет SHA-256 установщика, запускает его тихо, проверяет версию в `install.json`, запускает новую версию и ждёт health-файл; при сбое восстанавливает предыдущий установщик из кэша.
- **`AI-Soft-Scan-Setup-<версия>.exe`** — автономный WPF-установщик: светлая тема, выбор области/папки, UAC по необходимости, ярлыки, деинсталлятор, Uninstall-запись, кэш для отката.
- **Канал:** `channel.json` + detached-подпись `channel.json.sig`; SHA-256 и размер установщика; HTTPS обязателен, HTTP только для loopback/тестов и локального `file`. Подпись проверяется до разбора версии; подменённый манифест отклоняется.

### Где хранятся данные

| Что | Где |
|---|---|
| Настройки и параметры обновлений | `%APPDATA%\AISoft\Scan\settings.xml` |
| Скачанные обновления и состояние | `%LOCALAPPDATA%\AISoft\Scan\updates\` |
| Установщик обновления | `...\updates\downloads\<версия>\AI-Soft-Scan-Setup-<версия>.exe` |
| Кэш установщиков для отката | `...\updates\cache\AI-Soft-Scan-Setup-<версия>.exe` |
| Агент (рабочая копия) | `...\updates\runner\AISoftScan.Updater.exe` |
| Состояние и результат | `...\updates\update-state.json`, `update-result.json` |
| Журналы | `...\updates\update.log`, `install-<версия>.log`, `rollback-<версия>.log` |
| Подтверждение здоровья | `...\updates\health\<token>.ok` |
| Журнал приложения | `%LOCALAPPDATA%\AISoft\Scan\logs\app.log` |
| Сканы | В выбранную пользователем папку; по умолчанию `Документы\AI Soft Scan` |

### Жизненный цикл обновления

1. После загрузки главного окна и поиска сканера (фоново) `UpdateService.CheckAsync` запрашивает подписанный манифест; автопроверка повторяется каждые 6 часов, ручная — в «Обновлениях».
2. Проверяются подпись, схема, канал, числовое сравнение SemVer, обязательность, минимальная версия, SHA-256 и политика URL.
3. Новая версия → плашка «Доступна версия X», release notes, «Что нового», «Позже» (запоминает пропуск; ручная проверка снова показывает), «Обновить».
4. Загрузка в `.part` с прогрессом и отменой; размер и SHA-256 сверяются с подписанным манифестом; при ошибке файл удаляется.
5. «Перезапустить и установить»: при несохранённых страницах предлагается сохранить документ; затем состояние записывается в `update-state.json`, агент копируется в `runner`, приложение штатно закрывается.
6. Updater устанавливает тихо `/VERYSILENT /UPDATE=1 /DIR=…`, проверяет `install.json`, запускает новый EXE с `--update-token … --updated …`, ждёт health до 30 с. Ошибка/несовпадение версии/нет health → откат на предыдущий установщик из кэша, запуск прежней версии с уведомлением.

### Ключи и инструменты сопровождения

Закрытый ключ подписи: RSA-3072. Локально — DPAPI-файл `AISoftScan/.signing/update-signing-key.dpapi` (не входит в Git и ZIP; **нужна защищённая резервная копия**). Для CI: `AISOFT_UPDATE_SIGNING_KEY_XML` или `AISOFT_UPDATE_KEY_FILE`.

```powershell
# Утилиты: UpdateTool.exe (keygen/sign/verify/hash) и AISoftScan.DemoFeed.exe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build-tool.ps1

# Сборка main, updater, установщика 1.2.0 и помещение установщика в release\demo-feed\releases\1.2.0
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build-demo-update.ps1

# Генерация и подпись manifest 1.2.0 для baseline 1.1.0
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\publish-demo-feed.ps1

# Полный релиз 1.2.0 + baseline 1.1.0 + feed + ZIP
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1

# После изменения только документации/отчётов — пересобрать ZIP без пересборки EXE
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1 -SkipBuild
```

Для публичного канала разместите установщики и `stable/channel.json` + `.sig` на HTTPS/CDN; адрес `https://…/stable/` укажите в окне «Обновления» или через `AISOFT_SCAN_UPDATE_FEED`. URL установщика в манифесте может быть относительным от `stable/` или абсолютным HTTPS. Старые каталоги `releases/<версия>` не перезаписывайте.

### GitHub Releases + GitHub Pages

В проекте подготовлен workflow `.github/workflows/release.yml`: по тегу `v*` или вручную он собирает релиз, подписывает `channel.json`, создаёт GitHub Release с установщиком и полным ZIP и публикует канал на GitHub Pages. Адрес канала GitHub Pages вшивается в сборку через `AISOFT_BUILD_FEED_URL` и становится `BuildInfo.DefaultUpdateFeedUrl`, поэтому установленное из GitHub приложение проверяет обновления автоматически. Пошаговая настройка (публичный репозиторий, Secret с ключом подписи, тег, проверка) — в [`docs/github-updates.md`](docs/github-updates.md).

## Проверка качества

```powershell
# Ядро: 128 проверок
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\build-tests.ps1
.\tests\bin\AISoftScan.Tests.exe

# UI-стенд: 61 проверка. Ему нужен синтетический подписанный канал 1.2.1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\make-ui-test-feed.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\build-ui-harness.ps1
.\tests\bin\UiHarness.exe

# E2E реальными процессами: baseline 1.1.0 -> 1.2.0 -> откат 1.2.1 -> удаление, 39 проверок
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\build-integration.ps1
.\tests\bin\UpdateIntegration.exe

# Установщик: скриншоты 17–18, переключение области установки
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\build-setup-harness.ps1
.\tests\bin\SetupHarness.exe

# PDF: multi.pdf — 3 стр., single.pdf — 1, rotated.pdf — 2
python .\tests\verify_pdf.py .\tests\bin\out\pdf\multi.pdf 3
python .\tests\verify_pdf.py .\tests\bin\out\pdf\single.pdf 1
python .\tests\verify_pdf.py .\tests\bin\out\pdf\rotated.pdf 2
```

Фактические результаты 1.2.0:

- **128 / 128** CoreTests: геометрия/кадрирование, настройки, цветовые режимы, поворот, PNG/JPG/PDF, серия и перезапись, отмена, временные файлы, Winspool, диагностика; SemVer, JSON-манифест, поддельная подпись, RSA-SHA256, запрет небезопасного HTTP, подмена `channel.json`, проверка подписанного канала 1.2.0 и загрузка установщика с SHA-256.
- **61 / 61** UiHarness: все функции сканирования/сохранения/диагностики/«О программе» и сценарии обновлений после редизайна.
- **39 / 39** UpdateIntegration: реальная тихая установка baseline 1.1.0 → локальный HTTP-канал `stable` 1.2.0 → подпись → загрузка 549 376 байт → updater → `HEALTH OK version=1.2.0` → работающее приложение 1.2.0 → сбой 1.2.1 → `rolled_back` на 1.2.0 → удаление с сохранением данных. Логи: [`artifacts/update-e2e/`](artifacts/update-e2e/).
- **PDF:** `multi.pdf` 3 страницы (цветная JPEG + Gray/Flate), `single.pdf` 1, `rotated.pdf` 2 со смешанными ориентациями; `pypdf strict=True` + Pillow.
- **EntryProbe:** настоящий `Program.Main`, окно создано, WPF-цикл, возврат 0.

Протоколы: [`artifacts/test-report.txt`](artifacts/test-report.txt), [`artifacts/update-integration.txt`](artifacts/update-integration.txt), [`artifacts/pdf-validation.txt`](artifacts/pdf-validation.txt).

### Ограничения и что не проверено

- **Физическое сканирование MA2001w** в среде сборки не выполнялось: WIA вернул `E_ACCESSDENIED`. Код сканирования/поворота/PDF не менялся в 1.2.0; проверены UI, синтетика, PDF и Winspool-очередь.
- **Program Files / HKLM / общие ярлыки / UAC** не проверялись: в среде нет прав администратора. Реализованы выбор области, запись HKCU/HKLM, общие/пользовательские ярлыки и самоповышение через `runas`; E2E — для per-user установки в тестовом корне. Нужен контрольный запуск «Для всех пользователей» на обычном ПК.
- **EXE и установщик не подписаны Authenticode** (нет сертификата); подписан только манифест канала ключом RSA-3072. SmartScreen может предупреждать. Для публичного релиза желательны Code Signing и timestamp.
- **Публичный HTTPS-хостинг** не предоставлен; в комплекте локальный канал. Для клиентов укажите свой HTTPS-адрес и выложите файлы.
- **UI-стенд** 12–16 использует синтетический подписанный канал 1.2.1, чтобы работающая версия 1.2.0 показывала «доступно обновление»; реальный переход 1.1.0 → 1.2.0 проверен CoreTests и E2E.
- Ветка «новая версия установилась, но не подтвердила health за 30 с» реализована, но в E2E проверен откат по несовпадению версии.
- Тёмная тема в 1.2.0 не поставляется.
- Нет OCR, автоподатчика и сетевого сканирования. Только USB/WIA.

## Скриншоты и отчёт

- [REPORT-1.2.0.md](report/REPORT-1.2.0.md) — полный отчёт о редизайне, исследовании, проверках и ограничениях.
- [docs/design-direction.md](docs/design-direction.md) — бриф, выводы по конкурентам, токены и реализация.
- [artifacts/](artifacts/) — 18 PNG-снимков 1.2.0, протоколы и логи E2E.

Ключевые снимки: [основной экран](artifacts/02-document.png), [предпросмотр](artifacts/03-preview-crop.png), [сохранение](artifacts/05-save-dialog.png), [диагностика](artifacts/07-diagnostics-ready.png), [обновления](artifacts/12-update-banner.png), [окно обновлений](artifacts/14-update-dialog.png), [установщик](artifacts/17-installer.png).

## Структура проекта

```
AISoftScan/
  version.json                     версия 1.2.0, канал, release notes
  build.ps1                        генерация BuildInfo.g.cs + main EXE
  package.ps1                      релиз 1.2.0 + baseline + feed + ZIP
  src/                             WPF-приложение (Theme.xaml, Controls.cs, MainWindow*.cs, Update*.cs…)
  updater/                         UpdaterProgram.cs — агент установки, health, откат
  installer/                       InstallerCore.cs, SetupWindow.cs, SetupProgram.cs — установщик
  tools/                           UpdateTool, FeedServer, build-demo-update, publish-demo-feed, make-ui-test-feed
  tests/                           CoreTests, UiHarness, UpdateIntegration, SetupHarness, verify_pdf.py
  assets/                          синяя иконка PNG/ICO, make_icon.py
  docs/design-direction.md         дизайн-направление и конкуренты
  report/REPORT-1.2.0.md           отчёт о выпуске
  artifacts/                       скриншоты и протоколы
  dist/                            AISoftScan.exe, AISoftScan.Updater.exe, setup-ы
  release/                         установщик 1.2.0, полный ZIP, demo-feed, baseline 1.1.0, legacy
```

Сборка не требует Visual Studio, NuGet и сети: `csc.exe` C# 5 из .NET Framework 4.8, WPF и встроенные ресурсы.

## Автор

**AI Soft** · Разработано и проверено. Колычев А.А.
