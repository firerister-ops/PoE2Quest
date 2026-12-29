# PoE2 Quest

## Обязательное делегирование

Рабочий чат может вести работу без сабагентов только при одной текущей задаче. При появлении двух или более текущих задач ведущий обязан сразу вызвать сабагентов и делегировать им конкретную работу, даже если задачи короткие. Отдельные шаги и уточнения одной задачи, завершённые, отменённые и явно поставленные на паузу задачи в порог не входят. Если инструмент запуска недоступен, сообщи точный блокер и веди самостоятельно не более одной текущей задачи. Ведущий отвечает за проверку и интеграцию. Правило не даёт разрешения на переписку с другими рабочими чатами.

Start with [README](README.md), [quest graph](docs/quest-graph.md) and [campaign audit](docs/campaign-audit.md). This campaign guide retains `POE2Radar.Core` and `POE2Radar.Overlay` as project names. Check quest prerequisites, missed transitions, route selection and localized display against the current graph.

Build `dotnet build src/POE2Radar.Overlay/POE2Radar.Overlay.csproj -c Quest -p:Platform=x64`. Exercise the executable harness with `dotnet run --project tests/CampaignGuide.Tests.csproj -c Release -p:Platform=x64` and repeat with `-c Quest`. Verify packaging separately against [update.json](update.json) and retain [third-party notices](THIRD-PARTY-NOTICES.md).
