# Spike фазы 1

Проверяем два главных технических риска до начала основной разработки:

1. Можно ли из .NET работать с прод-сервером через cookie (`HttpClient` + `CookieContainer`)
   и `Socket.IO`?
2. Реализуем ли WYSIWYG drag-n-drop в WPF без сторонних библиотек?

## 1. Авторизация и Socket.IO

Проект: [`TaskBoard.Spike`](./TaskBoard.Spike). Консольное приложение, ходит на
`https://bibza.ru`.

```powershell
dotnet run --project spike/TaskBoard.Spike -c Release
```

Что делает:
- регистрирует временный аккаунт (на проде подтверждение email скрыто);
- сохраняет cookie через `CookieContainer`;
- проверяет `GET /auth/me`, создаёт доску;
- подключается `SocketIOClient` с заголовком `Cookie: token=...`;
- делает `board:join`, получает `board:state`;
- отправляет `card:create`, получает `card:created`;
- переподключается новым клиентом и проверяет, что карточка есть в снапшоте;
- удаляет тестовую доску.

Результат на 2026-12-13:

```
OK   регистрация — HTTP 201, emailVerified=True
OK   cookie token получена — есть
OK   GET /auth/me
OK   создание доски
OK   доска: колонки получены
OK   Socket.IO handshake с cookie
OK   board:join → board:state — колонок: 3
OK   card:create → card:created — Spike card
OK   реконнект: снапшот с карточкой
[cleanup] доска удалена: HTTP 200

Итого: 9/9
```

### Выводы

- **Cookie работает и для REST, и для Socket.IO handshake.** Дополнительный
  `POST /api/auth/token` (Bearer) на первом этапе **не нужен**.
- `ExtraHeaders["Cookie"] = "token=..."` в `SocketIOOptions` передаётся на handshake.
- Транспорт по умолчанию (polling + upgrade to WebSocket) работает; принудительный
  WebSocket не требуется.
- `SocketIOClient` 4.0.5 совместим с .NET 10 и Socket.IO v4.
- События: `ctx.GetValue<JsonElement>(0)` для первого аргумента; `EmitAsync` принимает
  `IEnumerable<object>` (`new object[] { payload }`).
- Реконнект новым клиентом с той же cookie работает; штатный auto-reconnect библиотеки
  используем в приложении.

Тестовый аккаунт остаётся на проде (удаления аккаунтов в API нет), доска удаляется.
Для регулярных проверок лучше создать отдельный тестовый аккаунт и использовать его.

## 2. WPF drag-n-drop

Проект: [`TaskBoard.DragSpike`](./TaskBoard.DragSpike). Окно с тремя колонками.

```powershell
dotnet run --project spike/TaskBoard.DragSpike -c Release
```

Подход:
- `MouseLeftButtonDown` на карточке → запоминаем источник;
- после порога 5 px — захват мыши, «призрак» карточки на `Canvas` поверх окна;
- **исходная карточка убирается из коллекции**, поэтому в колонке не остаётся её слот
  и не появляется «лишнее» место;
- `InputHitTest` + подъём по визуальному дереву находит колонку под курсором;
- в целевую коллекцию вставляется временный `CardItem.IsPlaceholder` — он рисуется
  пунктирной рамкой на месте будущего дропа;
- на отпускании placeholder удаляется, карточка вставляется в нужную коллекцию и индекс;
- при отмене/дропе вне колонок карточка возвращается на исходное место.

Проверено:
- проект собирается без предупреждений;
- приложение запускается и не падает при старте.

Ручная проверка (нужна глазами): перетащить карточку внутри колонки, между колонками,
отпустить вне колонок; убедиться, что «тень» стоит на месте дропа.

### Вывод

Подход жизнеспособен: не нужна сторонняя DnD-библиотека, «тень» и призрак делаются
штатными средствами WPF. В основном приложении логику вынесем в контроллер/сервис,
привяжем к позициям сервера и событиям.

## 3. Realtime-обёртка Core (фаза 4)

Проект: [`TaskBoard.RealtimeSpike`](./TaskBoard.RealtimeSpike). Проверяет не только
Socket.IO, но и `TaskBoardApiClient` + `SocketIoBoardRealtime` + `BoardStateReducer`.

```powershell
dotnet run --project spike/TaskBoard.RealtimeSpike -c Release
```

Результат на 2026-12-13:

```
OK   регистрация
OK   cookie сессии
OK   доска и колонка созданы
OK   Socket.IO подключён
OK   board:state получен и применён — колонок: 3
OK   card:create → card:created — Realtime card
OK   ошибок сокета нет
OK   отключение
[cleanup] доска удалена

Итого: 8/8
```

Вывод: обёртка `IBoardRealtime` работает на проде, reducer применяет снапшот и дельту.

## Ограничения spike

- Нет автотестов UI (проверка глазами).
- Данные не сохраняются, реального API в DnD-прототипе нет.
- Сетевые ошибки/реконнект проверены только базово.
