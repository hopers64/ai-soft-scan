# Обновления AI Soft Scan через GitHub

В репозитории подготовлен рабочий процесс `.github/workflows/release.yml`: он собирает релиз, подписывает манифест, создаёт **GitHub Release** с установщиком и публикует подписанный канал на **GitHub Pages**. Приложение из такого релиза по умолчанию проверяет GitHub Pages и обновляется без ручного ввода адреса.

## Что где лежит

| Что | Где |
|---|---|
| Установщик и полный ZIP | GitHub Release, тег `v<версия>`: `https://github.com/OWNER/REPO/releases/tag/v1.2.0` |
| Подписанный манифест | GitHub Pages: `https://OWNER.github.io/REPO/stable/channel.json` и `.sig` |
| Страница статуса для человека | `https://OWNER.github.io/REPO/` (генерируется из `tools/github-pages-template.html`) |
| Адрес канала, встроенный в приложение | `BuildInfo.DefaultUpdateFeedUrl` — вычисляется workflow из `owner/repo` |
| Закрытый ключ подписи | только GitHub Actions Secret `AISOFT_UPDATE_SIGNING_KEY_XML`; в репозиторий не попадает |

Репозиторий должен быть **публичным**: только тогда GitHub Release assets скачиваются приложением без авторизации и GitHub Pages доступен на бесплатном плане. Для закрытого репозитория понадобится отдельный HTTPS-хостинг установщиков.

## 1. Создать репозиторий и отправить проект

Корнем репозитория должна быть папка `AISoftScan` (в ней лежат `version.json`, `build.ps1`, `.github\workflows\release.yml` и исходники). Пример для GitHub CLI:

```powershell
cd D:\deepseek\общие вопросы\AISoftScan
gh auth login
gh repo create OWNER/ai-soft-scan --public --source . --remote origin --push
```

Если репозиторий уже создан вручную:

```powershell
git init
git add .
git commit -m "AI Soft Scan 1.2.0"
git branch -M main
git remote add origin https://github.com/OWNER/REPO.git
git push -u origin main
```

Проверьте, что в репозитории есть `.github/workflows/release.yml` и `release/legacy/AI-Soft-Scan-Setup-1.1.0.exe` (последний нужен для демонстрации и E2E; `.signing/` и `private-key.xml` игнорируются `.gitignore`).

## 2. Включить GitHub Pages и права workflow

В настройках репозитория:

- **Settings → Actions → General → Workflow permissions:** `Read and write permissions` (workflow также объявляет `contents: write`, `pages: write`, `id-token: write`).
- **Settings → Pages → Build and deployment → Source:** `Deploy from a branch`, ветка **`gh-pages`**, папка **`/ (root)`**. Workflow сам обновляет ветку `gh-pages` (содержимое `release/github-pages`: `stable/channel.json`, `.sig`, `index.html`) и пушит её через `GITHUB_TOKEN`. Ветка `gh-pages` создаётся при первой публикации; для нового репозитория её можно создать пустым коммитом или запустить workflow дважды после появления ветки. Такой способ не зависит от ограничений окружения `github-pages`, которые обычно запрещают деплой из тегов.
- Если для окружения `github-pages` включено ручное подтверждение, подтвердите первый деплой.

## 3. Добавить ключ подписи в секрет GitHub

Нужен существующий закрытый ключ RSA-3072, соответствующий встроенному открытому ключу `src/UpdatePublicKey.xml` (отпечаток `0508d8f…dfd5`). Не создавайте новый ключ для этого workflow: приложение не примет манифест, подписанный другим ключом.

Локально экспортируйте закрытый ключ из DPAPI-файла во временный XML и сразу загрузите его в секрет:

```powershell
cd D:\deepseek\общие вопросы\AISoftScan
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build-tool.ps1

$env:AISOFT_UPDATE_KEY_FILE = (Join-Path (Get-Location) '.signing\update-signing-key.dpapi')
.\tools\bin\UpdateTool.exe export-private-xml .\private-key.xml

# GitHub CLI читает XML из stdin; можно также вставить содержимое файла в Settings → Secrets and variables → Actions вручную.
Get-Content -LiteralPath .\private-key.xml -Raw | gh secret set AISOFT_UPDATE_SIGNING_KEY_XML --repo OWNER/REPO

Remove-Item -LiteralPath .\private-key.xml -Force
Remove-Item Env:\AISOFT_UPDATE_KEY_FILE
```

`export-private-xml` намеренно не печатает ключ в консоль. Файл `private-key.xml` добавлен в `.gitignore`; после загрузки в GitHub удалите его. **Никому не отправляйте этот XML и не коммитьте его.** Секрет `GITHUB_TOKEN` создаётся GitHub автоматически.

## 4. Запустить выпуск

### Вариант А: тегом (основной)

Версия в `version.json` и тег должны совпадать (`1.2.0` ↔ `v1.2.0`):

```powershell
git tag v1.2.0
git push origin v1.2.0
```

Workflow `Release and update feed` выполнит:

1. Проверит соответствие тега и `version.json`.
2. Соберёт приложение с вшитым адресом канала GitHub Pages (`AISOFT_BUILD_FEED_URL`).
3. Подпишет манифест и соберёт полный ZIP (`package.ps1`).
4. Запустит CoreTests (128 проверок).
5. Создаст GitHub Release `v1.2.0` и приложит:
   - `AI-Soft-Scan-Setup-1.2.0.exe`;
   - `AI-Soft-Scan-1.2.0-portable.zip`.
6. Сформирует `release/github-pages/stable/channel.json` + `.sig` и страницу `index.html`.
7. Опубликует их на GitHub Pages.

### Вариант Б: ручной запуск

Действия → **Release and update feed** → **Run workflow**:

- `min_supported_version`: `1.1.0` (для 1.2.0), для следующих версий — минимальная поддерживаемая версия;
- `mandatory`: `false` (или `true`, чтобы скрыть «Позже» и пометить обновление обязательным);
- `feed_url`: оставьте пустым для стандартного `https://OWNER.github.io/REPO/stable/`. Можно указать полный HTTPS-адрес своего канала/кастомного домена, например `https://dl.aisoft.ru/aisoftscan/stable/`.

Для кастомного домена также можно один раз прописать в `version.json`:

```json
"updateFeedUrl": "https://dl.aisoft.ru/aisoftscan/stable/"
```

Тогда workflow будет использовать его и для тегов, и для ручного запуска без поля `feed_url`.

## 5. Проверить

После успешного workflow:

```powershell
# Публичный манифест и подпись
Invoke-WebRequest https://OWNER.github.io/REPO/stable/channel.json
Invoke-WebRequest https://OWNER.github.io/REPO/stable/channel.json.sig

# Скачанный манифест должен содержать version = версии релиза и абсолютный URL GitHub Release
$m = (Invoke-WebRequest https://OWNER.github.io/REPO/stable/channel.json).Content | ConvertFrom-Json
$m.version
$m.installer.url
$m.installer.sha256

# Скачать установщик по URL из манифеста и сверить SHA-256
$file = Join-Path $env:TEMP 'AI-Soft-Scan-Setup.exe'
Invoke-WebRequest $m.installer.url -OutFile $file
(Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -eq $m.installer.sha256
```

Установите приложение из **GitHub Release** (не из старой локальной сборки). В окне «Обновления» адрес канала должен быть `https://OWNER.github.io/REPO/stable/`; он вшит в сборку workflow. При запуске приложение само проверит канал.

Полный сквозной сценарий обновления можно прогнать не только через локальный `DemoUpdate.cmd`, но и через публичный GitHub-канал (на обычном ПК с доступным Schannel/.NET HTTPS):

```powershell
$env:AISOFT_E2E_PUBLIC_FEED = 'https://OWNER.github.io/REPO/stable/'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\build-integration.ps1
.\tests\bin\UpdateIntegration.exe
Remove-Item Env:\AISOFT_E2E_PUBLIC_FEED
```

Тест установит baseline 1.1.0, скачает подписанный манифест с GitHub Pages, проверит RSA-подпись, скачает установщик по ссылке GitHub Release, сверит SHA-256, выполнит обновление, health-check, откат и удаление. В изолированной среде DSH этот прогон может быть недоступен: там .NET Framework/Schannel возвращает `SEC_E_NO_CREDENTIALS` на любой внешний HTTPS (при этом `gh` и GitHub API работают). Это ограничение среды, а не канала.

Для следующего релиза:

1. Поднять `version` и `notes` в `version.json` (например, `1.2.1`).
2. Закоммитить изменения.
3. Поставить и отправить тег `git tag v1.2.1; git push origin v1.2.1`.
4. Workflow опубликует новый Release и обновит `stable/channel.json`; установленные версии 1.2.0 (собранные из GitHub) увидят обновление автоматически.

Старые версии установщиков остаются привязанными к своим GitHub Release; манифест всегда указывает на последнюю опубликованную версию. Предыдущий установщик для отката хранится локально в `%LOCALAPPDATA%\AISoft\Scan\updates\cache`.

## Что нужно знать

- **Ветка `main` без тега** сама релиз не публикует: workflow запускается только тегом `v*` или вручную.
- **Версия 1.2.0, собранная до подключения GitHub**, не содержит вшитого интернет-адреса. Для неё один раз впишите `https://OWNER.github.io/REPO/stable/` в окне «Обновления» или установите сборку из GitHub Release. Все последующие сборки workflow уже имеют адрес по умолчанию.
- **GitHub Release asset URL** (`https://github.com/OWNER/REPO/releases/download/v…`) отдаёт редирект на `objects.githubusercontent.com`; наш загрузчик следует HTTPS-редиректам. Проверка реального GitHub-канала с внешней сети возможна только после создания вашего репозитория — в этой рабочей среде GitHub remote не настроен.
- **Доступность GitHub** из России может быть нестабильной. Для устойчивой работы клиентов используйте кастомный домен/зеркало или объектное хранилище, но подпись манифеста и формат канала остаются те же.
- **Code Signing Windows** не заменяется: подпись манифеста RSA-3072 защищает обновление, но EXE/установщик желательно дополнительно подписать Authenticode-сертификатом (`signtool`) в workflow перед созданием Release. Это отдельный шаг и сертификат.
- **Приватный репозиторий** не подходит для бесплатного GitHub Pages и анонимной загрузки Release assets приложением. Используйте публичный репозиторий либо внешний HTTPS-хостинг.
- **Локальные тесты и демо** (`DemoUpdate.cmd`, `file://`, `127.0.0.1`) остаются в проекте и продолжают работать через `AISOFT_SCAN_UPDATE_FEED`, переопределяя встроенный адрес GitHub.

## Проверка workflow локально

```powershell
# Сборка с имитацией адреса GitHub Pages
$env:AISOFT_BUILD_FEED_URL = 'https://OWNER.github.io/REPO/stable/'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build-tool.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
Select-String -Path .\src\BuildInfo.g.cs -Pattern 'DefaultUpdateFeedUrl'

# Страница и манифест для GitHub Release (dry-run, локальный ключ подписи)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\publish-github-pages.ps1 `
  -Version 1.2.0 -InstallerPath .\release\AI-Soft-Scan-Setup-1.2.0.exe `
  -ReleaseAssetUrl 'https://github.com/OWNER/REPO/releases/download/v1.2.0/AI-Soft-Scan-Setup-1.2.0.exe' `
  -SiteDir .\release\github-pages -BaseVersion 1.1.0
```

После локального dry-run пересоберите обычный демо-релиз без `AISOFT_BUILD_FEED_URL`, чтобы не оставить в `dist` адрес несуществующего репозитория.
