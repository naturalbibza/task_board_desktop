# Task Board Desktop

Нативный Windows-клиент (WPF, .NET 10) для [Task Board](https://bibza.ru) —
канбан-доски с реальным временем и ролями. Работает с тем же сервером, что и веб-версия.

- **Сервер:** https://bibza.ru (API v2.0)
- **Веб-репозиторий:** https://github.com/naturalbibza/task_board
- **Формат поставки:** portable exe (без установки и прав администратора)
- **Язык интерфейса:** русский
- **Версия:** 1.0.1
- **Статус:** фазы 0–12 пройдены (спеки, spike, каркас, Core, realtime, вход, доски,
  доска, участники/шаблоны, профиль, UX-полировка, portable-сборка, приёмка 1.0)
- **Spike:** [`spike/README.md`](spike/README.md)

## Документация

- [`specs/001-desktop/spec.md`](specs/001-desktop/spec.md) — требования и критерии приёмки
- [`specs/001-desktop/plan.md`](specs/001-desktop/plan.md) — архитектура, стек, риски
- [`specs/001-desktop/tasks.md`](specs/001-desktop/tasks.md) — фазы работ
- [`specs/constitution.md`](specs/constitution.md) — принципы проекта
- [`docs/api-contract.md`](docs/api-contract.md) — контракт сервера (копия веб-контракта v2.0)
- [`AGENTS.md`](AGENTS.md) — правила разработки

## Стек

C# / .NET 10 LTS · WPF · CommunityToolkit.Mvvm · Microsoft.Extensions.* ·
HttpClient + CookieContainer · SocketIOClient · System.Text.Json · xUnit ·
GitHub Actions (Windows)

## Структура

```
src/TaskBoard.Core/       API-клиент, модели, realtime, состояние, права
src/TaskBoard.Desktop/    WPF: экраны, ViewModels, темы, контролы, иконка
tests/                    unit-тесты Core и ViewModels
docs/                     контракт сервера
specs/                    SDD: требования, план, задачи
scripts/publish.ps1       portable-сборка (single-file exe + zip)
scripts/sign.ps1          самоподписанный сертификат и подпись exe
```

## Сборка и запуск

Требуется Windows 10 1809+ и .NET SDK 10 (для разработки).

```powershell
dotnet restore
dotnet build -c Release -warnaserror
dotnet test
dotnet run --project src/TaskBoard.Desktop
```

## Portable-сборка

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1
```

Скрипт публикует self-contained single-file приложение под `win-x64` и создаёт:

- `artifacts/portable/TaskBoard.exe` — готовый exe (≈60–65 МБ, .NET внутри);
- `artifacts/TaskBoard-desktop-win-x64-<версия>.zip` — архив для передачи;
- SHA256 exe выводится в консоль.

`appsettings.json` рядом с exe не обязателен, но если он есть — используется для
настройки сервера. Параметры скрипта: `-Runtime win-arm64`, `-Version 1.2.3`,
`-Sign`, `-NoZip`.

Пользовательские данные (сессия, настройки, логи) всегда пишутся в
`%LocalAppData%\TaskBoard`; рядом с exe ничего не создаётся. Поэтому exe можно
запускать из любой папки, с флешки или из read-only каталога.

## Настройка сервера

По умолчанию используется `https://bibza.ru`. Переопределение — по приоритету:

1. переменная окружения `TASKBOARD_SERVER_URL`;
2. `App:ServerUrl` в `appsettings.json` рядом с exe;
3. значение по умолчанию.

Тема, размер и позиция окна хранятся в `%LocalAppData%\TaskBoard\settings.json`,
cookie-сессия — в `session.dat` (шифруется DPAPI под текущего пользователя Windows).

## Подпись

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\sign.ps1
```

Скрипт ищет code-signing сертификат `CN=Task Board Desktop` в
`Cert:\CurrentUser\My`, при отсутствии создаёт самоподписанный (RSA 3072, 5 лет)
и подписывает `artifacts/portable/TaskBoard.exe` (SHA-256, метка времени DigiCert).
Публичный сертификат сохраняется в `artifacts/certs/task-board-desktop.cer`.

- Приватный ключ остаётся в хранилище пользователя; `*.pfx`, `*.snk`, `*.cer`
  и `artifacts/` исключены из git.
- Для переноса ключа на другую машину: `sign.ps1 -PfxPath D:\secrets\taskboard.pfx`
  (пароль запрашивается интерактивно). Файл pfx нельзя коммитить.
- Самоподписанный сертификат не является доверенным на других ПК — SmartScreen
  может показать предупреждение. Это ожидаемо.

Доверие на своём ПК (необязательно, Windows покажет подтверждение):

```powershell
certutil -addstore -user TrustedPublisher artifacts\certs\task-board-desktop.cer
certutil -addstore -user Root artifacts\certs\task-board-desktop.cer
```

`signtool.exe` используется, если найден Windows SDK; иначе подпись ставится через
`Set-AuthenticodeSignature`. Для офлайн-среды есть флаг `-NoTimestamp`.

## CI

GitHub Actions (`.github/workflows/ci.yml`, `windows-latest`):

- push/PR: restore → build (`-warnaserror`) → test;
- portable publish → artifact `task-board-desktop-win-x64` (zip, 14 дней);
- push тега `v*` → дополнительный job создаёт GitHub Release с zip.

Артефакт CI не подписывается: для подписи нужен приватный ключ, которого нет в
репозитории. Подписывайте релиз локально через `scripts/sign.ps1` (или добавьте
pfx в secrets отдельным решением).

## Ограничения

- Только Windows 10 1809+ / Windows 11, x64 (arm64 собирается скриптом, но не тестировался).
- Нет установщика, автообновления, трея и уведомлений — новая версия ставится
  заменой exe.
- Одно окно; модальные диалоги и тосты — внутри окна.
- Нет офлайн-режима и буферизации изменений: нужен доступ к серверу.
- Самоподписанная подпись не заменяет публичный code-signing сертификат.

## Тестирование

```powershell
dotnet test
```

Приёмка проводится на проде (`https://bibza.ru`) с тестовыми аккаунтами.
Автотесты ядра и ViewModel'ей запускаются через `dotnet test`; CI собирает,
тестирует и публикует portable-артефакт на `windows-latest`.

## Приёмка 1.0 (2026-12-14)

- **API/realtime на проде:** 44/44 проверки (регистрация, роли OWNER/ADMIN/EDITOR/VIEWER,
  инвайты и отзыв, удаление участника, архив/восстановление, шаблоны и их приватность,
  профиль и контакты, logout-all, смена пароля, realtime ≤ 1 с, presence, «редактирует»,
  разрыв связи и досинхронизация снапшота).
- **UI на проде:** вход/восстановление сессии, выход, 401 в середине сессии → экран входа
  с тостом; список досок (поиск, избранное, архив), создание/редактирование/удаление
  карточек, DnD, участники и инвайты, профиль, архивный режим, роли, две сессии
  одновременно (presence 2, realtime-карточка и «редактирует»), светлая/тёмная темы,
  F1/Esc, тосты.
- **Portable:** `TaskBoard.exe` 1.0.1 (подписан) запускается из пустой папки без
  `appsettings.json`, без установленного .NET (проверено с отключённым поиском
  shared runtime) и без прав администратора.
- **CI:** workflow `ci` на `windows-latest` — build + test + portable artifact
  `task-board-desktop-win-x64`; релиз по тегу `v*`.
- **Осталось проверить на целевом ПК:** масштабирование 150/200% (D12) и запуск на
  машине без Visual Studio/.NET (D13); на машине разработки проверены PerMonitorV2,
  текущий масштаб и portable-режим.

## 1.0.1 — правки после ручного тестирования (2026-12-14)

- Главная: сетка досок всегда в три колонки, карточки шире; поля создания, поиска
  и фильтры компактнее, шаблоны в одной строке.
- Создание из шаблона — одна кнопка «Из шаблона» с диалогом выбора шаблона
  (список с названием и числом колонок).
- Поля и кнопки стали ниже; текст в полях выровнен по центру и не обрезается.
- Вкладки «Все / Избранное / Архив»: текст читается в тёмной теме, переключение
  мышью работает из любого состояния.
- Карточку нельзя бросить на поле ввода новой карточки — только в список карточек.
- Колонки по высоте содержимого; при переносе карточки в колонках добавляется место
  под одну карточку, после drop колонки снова сжимаются.
- Добавлен drag-n-drop колонок за заголовок (с индикатором вставки); пункты меню
  «Сдвинуть влево/вправо» остались как доступная альтернатива.
- Подтверждения удаления/архивации и выбор шаблона — тематические диалоги без
  системной рамки; заголовок главного окна меняет цвет под тему (DWM).
- Профиль: колесо мыши над полем ввода прокручивает страницу; Esc возвращает к доскам
  (аналогично Esc на экране регистрации).
- В карточке показывается текущая колонка (и её можно сменить).
- Esc закрывает карточку, участников, «О программе», профиль и регистрацию.
- Из заголовка колонки убрана лишняя стрелка меню; «⋯» открывает меню без неё.
- В профиле добавлена подсказка: масштаб интерфейса задаётся в Windows
  (Параметры → Дисплей → Масштаб), размер окна на него не влияет.
