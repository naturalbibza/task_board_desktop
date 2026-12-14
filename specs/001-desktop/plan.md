# Task Board Desktop — план реализации

Спецификация: [`spec.md`](./spec.md). Задачи: [`tasks.md`](./tasks.md).
Контракт сервера: [`docs/api-contract.md`](../../docs/api-contract.md).

## 1. Принципы

1. **Server-authoritative.** Окончательное состояние — в PostgreSQL. Клиент показывает
   данные сервера и отправляет намерения.
2. **Никакой второй бизнес-логики.** На клиенте только:
   - отображение и локальные оптимистичные эффекты;
   - матрица прав для UI (копия `shared/src/permissions.ts`, покрыта тестами);
   - сортировка/поиск уже загруженных списков.
3. **Контракт — из веба.** `docs/api-contract.md` копируется из веб-репозитория.
   Изменения только аддитивные; сервер меняем в веб-репозитории, а не здесь.
4. **Сначала спека, потом код.** Каждая фаза начинается с уточнения требований.
5. **Portable и без admin.** Один exe, данные в `%LocalAppData%\TaskBoard`.
6. **Русский UI, нативные контролы, веб-визуал.**

## 2. Стек и почему

| Слой | Выбор | Причина |
|---|---|---|
| Язык/платформа | C# 14, .NET 10 LTS, WPF | требование; LTS и установленный SDK |
| MVVM | CommunityToolkit.Mvvm | минимум кода, генераторы свойств/команд, без тяжёлых фреймворков |
| DI/конфиг/логи | Microsoft.Extensions.* | стандартно, без сторонних контейнеров |
| HTTP | `HttpClient` + `CookieContainer` | та же cookie-сессия, что в вебе |
| JSON | System.Text.Json | встроенный, camelCase, source-gen при желании |
| Realtime | `SocketIOClient` (spike) | совместимость с Socket.IO v4; fallback — свой Engine.IO-клиент |
| Хранение сессии | DPAPI (`ProtectedData`) | шифрование под текущего пользователя Windows |
| UI-стили | ResourceDictionary + WPF | «нативно, но похоже на веб», без MahApps |
| Иконки | Segoe Fluent Icons / Geometry | без внешних пакетов |
| Тесты | xUnit | простой стандарт |
| CI | GitHub Actions (windows-latest) | сборка, тесты, portable-артефакт |

Осознанно **не берём**: MahApps, Prism, ReactiveUI, Serilog, AutoMapper, EF Core
(клиент не работает с БД), Installer/MSIX, автообновление.

## 3. Структура решения

```
task_board_desktop/
├── TaskBoard.Desktop.sln
├── Directory.Build.props          # версия, nullable, warnings as errors
├── src/
│   ├── TaskBoard.Core/            # без WPF: API, модели, realtime, состояние, права
│   │   ├── Api/                   # TaskBoardApiClient, ApiException, endpoints
│   │   ├── Models/                # DTO (records) под api-contract
│   │   ├── Auth/                  # SessionStore (DPAPI), SessionState
│   │   ├── Realtime/              # IBoardRealtime, SocketIoBoardRealtime, события
│   │   ├── State/                 # BoardSnapshotReducer, сортировка, merge by id
│   │   ├── Permissions/           # BoardPermissions.Can + тесты
│   │   └── Settings/              # AppSettings, пути LocalAppData
│   └── TaskBoard.Desktop/         # WPF
│       ├── App.xaml(.cs)          # host, DI, глобальные ошибки
│       ├── MainWindow.xaml(.cs)   # оболочка, навигация, оверлеи
│       ├── Views/                 # Login, Boards, Board, Profile, dialogs
│       ├── ViewModels/
│       ├── Controls/              # ColumnControl, CardControl, BoardSurface, ToastHost
│       ├── Services/              # Navigation, Dialog, Toast, Theme, Clipboard, WindowState
│       ├── Themes/                # Light.xaml, Dark.xaml, Controls.xaml, Tokens.xaml
│       └── Resources/             # иконки, строки
├── tests/
│   ├── TaskBoard.Core.Tests/
│   └── TaskBoard.Desktop.Tests/   # ViewModels, сортировки, права
├── docs/
│   └── api-contract.md            # копия веб-контракта v2.0
├── specs/
│   ├── constitution.md
│   └── 001-desktop/{spec,plan,tasks}.md
├── scripts/
│   ├── publish.ps1                # self-contained single-file + zip
│   └── sign.ps1                   # самоподписанный сертификат + signtool
└── .github/workflows/ci.yml
```

Правило зависимостей: `Desktop → Core`, `Core` не знает про WPF. Всё, что можно
протестировать без окна, живёт в Core.

## 4. Авторизация и сессия

### Основной путь (spike)

1. `HttpClientHandler` c `CookieContainer`, `UseCookies = true`.
2. `POST /api/auth/login` → сервер ставит httpOnly cookie `token`; контейнер её сохраняет.
3. `GET /api/auth/me` подтверждает сессию.
4. Cookie `token` шифруется DPAPI и кладётся в
   `%LocalAppData%\TaskBoard\session.dat`.
5. При старте cookie загружается в контейнер, вызывается `/auth/me`; 401 → экран входа.
6. Socket.IO подключается с заголовком `Cookie: token=...`.

### Fallback (если SocketIOClient не умеет cookie)

Добавляем в **веб-репозиторий** аддитивный `POST /api/auth/token` (FR-50 веб-спеки):
- вход по email/паролю или обмен существующей cookie на короткоживущий Bearer;
- WS-handshake принимает `Authorization: Bearer` наряду с cookie;
- десктоп использует Bearer в памяти, cookie остаётся для веба.

Решение принимается по результату spike; сначала пробуем без изменений сервера.

### 401 и завершение сессии

Любой 401/`SESSION_INVALID` → очистка сессии, навигация на вход, тост «Сессия истекла».
Смена пароля/«выйти везде» обрабатываются так же.

## 5. Реальное время

- Обёртка `IBoardRealtime`:
  - `ConnectAsync`, `DisconnectAsync`;
  - `JoinBoardAsync(boardId)`, `LeaveBoardAsync`;
  - события: `BoardState`, `ColumnCreated/Updated/Moved/Deleted`, `CardCreated/Updated/Moved/Deleted`,
    `CardsCreated`, `BoardUpdated/Archived/Restored`, `MemberUpdated/Removed`, `Presence`, `Editing`, `Error`.
- После `connect` — `board:join`; сервер присылает `board:state`.
- Дельта-события применяются к `BoardState` через reducer (см. §6).
- Реконнект библиотеки; при восстановлении — повторный join и снапшот.
- Нет буферизации мутаций: без соединения действия блокируются.
- Watchdog не нужен, если библиотека корректно обрабатывает ping/pong; проверить в spike.

## 6. Состояние и синхронизация

- `BoardState`: доска, колонки, карточки, участники; коллекции отсортированы по `position`.
- Все списки — `ObservableCollection`; обновление через `Dispatcher` (UI-поток).
- Слияние по `id` (как `mergeById` в вебе):
  - `created` — добавить;
  - `updated` — заменить;
  - `moved` — заменить набор и пересортировать;
  - `deleted` — удалить.
- DnD: оптимистично переставить локально → отправить intent → применить серверное событие.
  При `ws:error` — тост и перезагрузка снапшота доски.
- Список досок: активные и архивные загружаются параллельно и кэшируются; вкладки не
  делают запросов.
- Поиск/сортировка — на клиенте (`ICollectionView`/LINQ).

### Позиции

Клиент не вычисляет окончательные позиции для сервера: отправляет `beforeId`/`afterId`.
Локально для оптимистичного показа можно использовать среднее, но источник истины —
следующее событие сервера.

## 7. Экраны и UI

### Оболочка

- Одно окно (`MainWindow`) с навигацией: Login → Boards → Board → Profile.
- Нативные заголовки окна (без кастомного chrome на v1); внутри — веб-подобный контент.
- Оверлеи для модалок и тостов — в пределах окна, чтобы не плодить окна.

### Экраны

| Экран | Содержимое |
|---|---|
| Вход/регистрация | email, пароль, имя; ошибки; ссылка на сервер (настройка) |
| Доски | вкладки, поиск, сортировка, карточки досок, создание/шаблон, меню владельца |
| Доска | шапка (название, роль, избранное, статус, участники, тема), баннер архива, колонки |
| Карточка | модалка: заголовок, описание, колонка, удалить/сохранить |
| Участники | список, роли, контакты, ссылки, email-приглашение |
| Профиль | поля профиля, пароль, «выйти везде», статус email (если включён) |

### Визуал

- Токены в `Themes/Tokens.xaml`: цвета светлой/тёмной темы, близкие к веб-палитре
  (background/foreground/muted/primary/destructive/border).
- Шрифт Segoe UI Variable / Segoe UI; размеры и радиусы как в вебе.
- Компоненты: Button (primary/secondary/outline/ghost/danger), Input, Card, Badge,
  Dialog overlay, Dropdown (ContextMenu/Popup), Tabs, Toast.
- Диалоги подтверждения и выбора шаблона — borderless WPF-окна в стиле приложения;
  заголовок главного окна красится под тему через DWM.
- Тема: системная (реестр `AppsUseLightTheme`), светлая, тёмная; сохраняется в настройках.
- Иконки: Segoe Fluent Icons (глифы) + простые Geometry.
- DnD: перетаскивание карточек и колонок с «призраком» и placeholder-«тенью»;
  колонки также можно двигать через меню (клавиатурный/доступный вариант).
- Клавиатура: `PreviewKeyDown` на доске; фокус на карточках/колонках; Enter/Esc/Space.
  Esc закрывает модалки и возвращает с профиля/регистрации.
- DPI: PerMonitorV2 в манифесте; проверка 100/150/200%. Масштаб задаётся в Windows,
  размер окна его не меняет (подсказка в профиле).

## 8. Ошибки, логи, настройки

- `ApiException` (status, code, message) + `NetworkException`; единый `ErrorPresenter`.
- Коды: UNAUTHORIZED/SESSION_INVALID → выход; FORBIDDEN/BOARD_ARCHIVED/EMAIL_NOT_VERIFIED →
  тост; VALIDATION → сообщение формы; RATE_LIMITED → текст.
- Глобальный обработчик `DispatcherUnhandledException` + `TaskScheduler.UnobservedTaskException`:
  лог и диалог, приложение не падает молча.
- Логи: `%LocalAppData%\TaskBoard\logs\desktop-YYYYMMDD.log`, 7 дней, без токенов/паролей.
- `appsettings.json` рядом с exe: `ServerUrl` (по умолчанию `https://bibza.ru`),
  `Theme`, `LogLevel`. Переопределение переменной окружения `TASKBOARD_SERVER_URL`.
- Настройки пользователя: `%LocalAppData%\TaskBoard\settings.json` (тема, размер/позиция окна).
- Проверка `apiVersion`: major должен совпадать с ожидаемым (2.x), иначе предупреждение.

## 9. Тестирование

- **Unit (Core):**
  - матрица прав (все роли/действия);
  - JSON DTO на примерах из контракта;
  - `TaskBoardApiClient`: успешные ответы и ошибки через fake `HttpMessageHandler`;
  - reducer: snapshot + каждое событие, merge, сортировка, удаление;
  - SessionStore: шифрование/расшифровка (DPAPI доступен на Windows).
- **Unit (ViewModels):** фильтрация/поиск/сортировка досок, can-edit, connection state,
  валидация форм.
- **Интеграция (ручная/локальная):** против `pnpm dev` веб-репозитория или прода.
- **UI-автотесты:** не в первой итерации (FlaUI опционально позже).
- **CI:** `dotnet restore`, `dotnet build -warnaserror`, `dotnet test`; публикация артефакта.
- **Ручной чек-лист:** по критериям D1–D15, два клиента, prod.

## 10. Сборка, portable, подпись

```powershell
dotnet publish src/TaskBoard.Desktop -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o artifacts/portable
```

- Результат: `artifacts/portable/TaskBoard.exe` (+ zip для передачи).
- Установщик не делаем.
- `scripts/sign.ps1`:
  - создаёт самоподписанный code-signing сертификат в `CurrentUser\My` (если нет);
  - подписывает exe (`signtool sign /sha1 ...`);
  - приватный ключ и pfx **не коммитятся** (в `.gitignore`).
- На чужом ПК сертификат не доверенный → SmartScreen может предупреждать. Это ожидаемо
  для self-signed; в README — как добавить сертификат в доверенные (по желанию).
- Версия из `Directory.Build.props` (1.0.0), отображается в «О программе».

## 11. CI/CD

`.github/workflows/ci.yml`:

- триггеры: push/PR в `main`, `workflow_dispatch`;
- `windows-latest`, `actions/setup-dotnet` с `10.0.x`;
- restore → build (Release, warnings as errors) → test;
- publish portable single-file → artifact `task-board-desktop-win-x64`;
- на тег `v*` — отдельный job с artifact/Release (по желанию).

Автодеплой не нужен: приложение portable, обновление — вручную новой версией.

## 12. Фазы и оценки

| Фаза | Результат | Оценка |
|---|---|---|
| 0 | Спека/план/задачи, AGENTS, контракт | 1 день |
| 1 | Spike: login → cookie → me → boards → socket join → card event; мини-DnD | 3–5 дней |
| 2 | Solution, проекты, DI, CI, пустое окно | 2 дня |
| 3 | Core API, DTO, ошибки, сессия DPAPI, права + тесты | 4–5 дней |
| 4 | Realtime-обёртка, reducer состояния, тесты | 4–6 дней |
| 5 | Вход/регистрация/оболочка/навигация | 3 дня |
| 6 | Список досок | 3–4 дня |
| 7 | Доска, карточки, DnD, клавиатура | 7–10 дней |
| 8 | Участники, роли, инвайты, шаблоны | 4–6 дней |
| 9 | Профиль, пароль, сессии | 2–3 дня |
| 10 | Темы, тосты, доступность, DPI, полировка | 4–6 дней |
| 11 | Portable-сборка, подпись, CI-артефакт, README | 3 дня |
| 12 | Приёмка на проде, чек-лист, релиз 1.0 | 3–5 дней |

Ориентир: MVP (0–7) — 3–4 недели, полный объём — 6–8 недель в спокойном темпе.

## 13. Риски и меры

| Риск | Мера |
|---|---|
| SocketIOClient несовместим с .NET 10 / Socket.IO v4 | spike первой фазой; fallback: Bearer + при необходимости свой Engine.IO-клиент |
| Cookie не проходит в WS-handshake | аддитивный `POST /api/auth/token` + Bearer (FR-50), меняем веб-репозиторий отдельно |
| WPF DnD сложнее веба | ранний прототип с adorner; fallback — drag с упрощённым превью + перенос через модалку |
| Расхождение прав C# и TS | матрица + тесты; при изменении веб-матрицы обновлять обе |
| Визуал «поехал» на 150–200% DPI | проверка на каждом этапе, векторы вместо растровых иконок |
| Self-signed SmartScreen | документировать; не считать багом; подпись локальным сертификатом |
| Тесты на проде создают данные | использовать тестовые аккаунты, убирать за собой, не трогать чужие доски |
| Утечка сессии в логах | запрет логирования cookie/token, DPAPI, code review |

## 14. Результаты spike (2026-12-13)

1. **Авторизация:** cookie работает и для REST, и для Socket.IO handshake. Bearer-эндпоинт
   не нужен. Подробности — [`spike/README.md`](../../spike/README.md).
2. **DnD:** подход «Canvas-призрак + placeholder в коллекции» подтверждён прототипом;
   сторонняя библиотека не требуется.
3. **Осталось решить перед UI:** кастомный title bar или нативный (на v1 — нативный).
4. **Осталось решить перед UI:** нужен ли экран настроек сервера (на v1 — файл/поле на входе).
