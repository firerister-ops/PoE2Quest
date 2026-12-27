# PoE2 Quest

Start with [README](README.md), [quest graph](docs/quest-graph.md) and [campaign audit](docs/campaign-audit.md). This campaign guide retains `POE2Radar.Core` and `POE2Radar.Overlay` as project names. Check quest prerequisites, missed transitions, route selection and localized display against the current graph.

Build `dotnet build src/POE2Radar.Overlay/POE2Radar.Overlay.csproj -c Quest -p:Platform=x64`. Exercise the executable harness with `dotnet run --project tests/CampaignGuide.Tests.csproj -c Release -p:Platform=x64` and repeat with `-c Quest`. Verify packaging separately against [update.json](update.json) and retain [third-party notices](THIRD-PARTY-NOTICES.md).
