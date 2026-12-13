# Task Board Desktop

Нативный Windows-клиент (WPF, .NET 10) для [Task Board](https://bibza.ru) —
канбан-доски с реальным временем и ролями. Работает с тем же сервером, что и веб-версия.

- **Сервер:** https://bibza.ru (API v2.0)
- **Веб-репозиторий:** https://github.com/naturalbibza/task_board
- **Формат поставки:** portable exe (без установки и прав администратора)
- **Язык интерфейса:** русский
- **Статус:** фазы 0–10 пройдены (спеки, spike, каркас, Core, realtime, вход, доски, доска, участники/шаблоны, профиль, UX-полировка)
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

## Структура (план)

```
src/TaskBoard.Core/       API-клиент, модели, realtime, состояние, права
src/TaskBoard.Desktop/    WPF: экраны, ViewModels, темы, контролы
tests/                    unit-тесты Core и ViewModels
docs/                     контракт сервера
specs/                    SDD: требования, план, задачи
scripts/                  publish.ps1, sign.ps1
```

## Сборка и запуск

Требуется Windows 10 1809+ и .NET SDK 10.

```powershell
dotnet restore
dotnet build -c Release -warnaserror
dotnet test
dotnet run --project src/TaskBoard.Desktop
```

Portable-сборка (после появления кода):

```powershell
powershell -File scripts/publish.ps1
```

Результат — self-contained single-file `TaskBoard.exe`, который можно запускать
без установки .NET и без прав администратора. Пользовательские данные (сессия,
настройки, логи) хранятся в `%LocalAppData%\TaskBoard`.

Текущий каркас уже пишет лог в `%LocalAppData%\TaskBoard\logs\desktop-YYYYMMDD.log`.
Сервер задаётся в `appsettings.json` (`App:ServerUrl`) или переменной
`TASKBOARD_SERVER_URL`.

## Тестирование

Приёмка проводится на проде (`https://bibza.ru`) с тестовыми аккаунтами.
Автотесты ядра запускаются через `dotnet test`; CI собирает и тестирует проект
на `windows-latest`.
