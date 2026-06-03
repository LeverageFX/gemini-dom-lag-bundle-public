# DOM Lag Analysis Bundle

Analyze this Sierra Chart + WPF DOM for CPU speed and lag.

Main question:

Is DOM lag coming from stale Sierra producer data or WPF/UI-thread render work?

Observed telemetry:

- DOM header often showed `Age 400-750ms`.
- WPF `Paint` was low.
- `Slow` frame count was `0`.
- Sierra chart update interval was later changed to `10ms`.

Key files:

- `ChrisStudies_DOMstats.cpp`: Sierra Chart ACSIL producer. Publishes book snapshots to shared memory.
- `ChrisStudies_DOM_external.cpp`: External DOM/chart feed and levels.
- `SierraSizingController/MainWindow.xaml.cs`: WPF DOM consumer, timer, MMF reads, render loop, ES follower sync.
- `SierraSizingController/MainWindow.xaml`: WPF layout.
- `SierraSizingController/DomRenderMetrics.cs`: FPS, paint, slow-frame, and age display support.
- `SierraSizingController/DomBrushCache.cs`: WPF brush cache.
- `SierraSizingController/SierraSizingController.csproj`: Project settings.

Please focus on:

1. Whether `Age` proves producer staleness or could be UI dispatcher delay.
2. Producer publish cadence in `ChrisStudies_DOMstats.cpp`.
3. WPF hot path in `RefreshDepth`, `RefreshDepthCore`, `PaintPriceLadder`, and chart-panel rendering.
4. Instrumentation needed to distinguish producer delay, dispatcher delay, render/layout delay, and stale sequence reads.
5. Low-risk changes that reduce CPU without breaking live DOM behavior.

Avoid broad refactors. Prioritize concrete file/line findings and small patch suggestions.
