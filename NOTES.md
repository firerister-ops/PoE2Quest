# PoE2Quest · кампания и проверки

- [README.md](README.md) — назначение, запуск, настройки, диагностика и сборка выбранной Beta.
- [docs/quest-graph.md](docs/quest-graph.md) — основная карта шести актов, условия переходов и границы данных; рядом её автономная [HTML-версия](docs/quest-graph.html) и [таблица связей маршрута](docs/quest-routes.psv).
- [docs/campaign-audit.md](docs/campaign-audit.md) и [docs/campaign-audit.csv](docs/campaign-audit.csv) — разбор контрольных случаев и матрица рисков II–VI актов.
- [docs/tracker-review.md](docs/tracker-review.md) и [docs/tracker-review.csv](docs/tracker-review.csv) — отдельная сверка переходов трекера, поездок и сохранения прогресса.
- [docs/speed-route-review.md](docs/speed-route-review.md) — проверка кратких маршрутов по источникам и трекеру.
- Для решений в коде сверять [CampaignTracker.cs](src/POE2Radar.Core/Game/CampaignTracker.cs), [CampaignGuide.cs](src/POE2Radar.Core/Game/CampaignGuide.cs), [CampaignObjectives.cs](src/POE2Radar.Core/Game/CampaignObjectives.cs), [campaign.csv](src/POE2Radar.Core/Game/campaign.csv), [objectives.csv](src/POE2Radar.Core/Game/objectives.csv), [TrackerChecks.cs](tests/TrackerChecks.cs) и [TravelUiChecks.cs](tests/TravelUiChecks.cs).

## Установленные границы и остатки

- PoE2Quest — самостоятельный продукт на форке POE2Radar. Совпадающие имена `POE2Radar.Core` и `POE2Radar.Overlay` обозначают код внутри PoE2Quest, а не зависимость на runtime POE2Radar. README указывает исходный fork commit `4765e83d22b2f763286ab20eda81864660ad399b`.
- Исторические результаты в `docs/` привязаны к указанным там сборкам и записям (аудит dev.25, обзор трекера dev.26, маршрут dev.29). Не использовать их числа как текущую статистику продукта. Они сохраняют условия, критерии и исходные ограничения.
- Подтверждённый повтор записей не является живой проверкой игры. В отчётах остаются пробелы по трекерным снимкам, наградам и применению предметов, генерациям зон, многоэтажным маршрутам и фактическим переходам; см. разделы «Что добрать»/ограничения в `docs/campaign-audit.md`, `docs/tracker-review.md` и `docs/speed-route-review.md`.

Исходные таблицы привязаны к отчётам о конкретных версиях. [Версия выбранной ветки](update.json) · [Изменения](CHANGELOG.md) · [Источники и лицензии](THIRD-PARTY-NOTICES.md).
