# Lighter Adaptive Engine — Product Roadmap

**Status:** Proposal  
**Baseline:** Lighter v1.29.1  
**Date:** 2026-12-14

## Why this exists

Brightness sliders, presets and schedules are now table stakes. To be the clear No. 1
Windows display utility, Lighter should become an **intelligent display automation platform**
that feels automatic, stays lightweight, and never fights the user.

The centerpiece is the **Lighter Adaptive Engine**: one priority-based engine that resolves
every display's state from context — foreground app, time, ambient light, power, idle state,
display topology and manual overrides — then applies it with smooth transitions and reliable
restore behavior.

## Current baseline (v1.14.0)

Already implemented:

- Phase 0 Adaptive Engine foundation: context capture, rule evaluation, state resolution,
  coalesced display writes and context diagnostics.
- Per-display brightness over DDC/CI, WMI and a software-dimming fallback.
- Per-display presets with targets, schedules (fixed and sunset/sunrise), battery dimming,
  idle auto-dim, display linking, warmth/gamma dimming.
- Sidebar UI, layout map, tray menu, quick controls panel.
- Configurable hotkeys, CLI/`lighter://` automation, single-instance named-pipe control.
- Diagnostics export, crash logs, verified updates with rollback, installer, CI tests.

What is missing is **context awareness** and a **single rule engine** so these mechanisms stop
being separate features and start cooperating.

## What “No. 1” means

- It makes the right adjustment without being asked.
- It never flickers, never overrides manual input accidentally, and always restores.
- It starts fast, uses little memory/CPU, and works offline without an account.
- It handles mixed monitor brands, DDC quirks and docking/undocking better than competitors.

## Design principles

1. **One state resolver.** All inputs produce a proposed display state; one engine decides what
   wins per monitor.
2. **Priority bands, not feature fights.** Every rule has a priority; the highest active rule
   wins. Lower rules can fill in values the higher rule does not specify.
3. **Manual input is sacred.** Any manual change wins immediately and suspends automation for a
   configurable period.
4. **Event-driven, not poll-driven.** Foreground, power, display and sensor changes are events.
   Timers only for schedules and idle detection.
5. **Smooth and quiet.** Coalesce writes, skip unchanged values, fade transitions, rate-limit DDC.
6. **Everything restorable.** Every temporary state has a restore path, including crash recovery.
7. **Optional intelligence.** AI and network features are optional; the core engine works
   offline.

## Architecture

### Pipeline

```
Context sources ──▶ Rule evaluator ──▶ State resolver ──▶ Display write queue ──▶ Monitors
      │                  │                    │                    │
 foreground          conditions           priority + merge      coalesce/fade
 power               priorities           manual override       retry/backoff
 idle                cooldowns            per-monitor target    backend choice
 ambient             temporary windows    restore stack         diagnostics
 topology
 time/schedules
 manual input
```

### Context sources

| Source | Mechanism | Cadence |
|---|---|---|
| Foreground app | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` | event |
| Fullscreen state | `SHQueryUserNotificationState` / window rect | event |
| Power source | `PowerModeChanged` | event |
| Idle | `GetLastInputInfo` | 10 s timer |
| Display topology | `WM_DISPLAYCHANGE` | event |
| Ambient light | Windows sensor API | sensor event |
| Time/schedule | minute-resolution timer | 30 s |
| Manual change | slider/tray/CLI | event |

### Rule model

```json
{
  "id": "coding",
  "enabled": true,
  "priority": 800,
  "match": { "process": "Code.exe", "fullscreen": false },
  "profile": "coding",
  "cooldownMs": 2000
}
```

Initial match types: process name, fullscreen, time window, power source, battery threshold,
display topology signature, idle state. Later: window title regex, AND/OR groups.

### Priority bands (proposal)

| Band | Source |
|---:|---|
| 1000 | Manual / pinned / blackout |
| 800 | Foreground app or game profile |
| 600 | Workspace profile (docked/undocked) |
| 500 | Temporary rule with expiry |
| 400 | Schedule (fixed, sunset/sunrise) |
| 300 | Battery automation |
| 200 | Idle auto-dim |
| 100 | Ambient-light adaptation |
| 0 | Base / last user state |

A rule may specify a partial profile. The resolver merges from highest to lowest per monitor,
so an app profile can change brightness without discarding a workspace’s color settings.

### Profiles

A profile is a named, partial display state:

```json
{
  "name": "coding",
  "targets": [
    {
      "monitor": "LEN40A9",
      "brightness": 70,
      "warmth": 15,
      "gammaDimming": false,
      "contrast": 60
    }
  ]
}
```

Targets resolve by hardware ID (preferred) then role (primary/secondary) then all displays.
Profiles can also be linked to presets for backward compatibility.

### Restore and override

- Entering a higher-priority state pushes the previous effective state on a restore stack.
- Leaving it pops and fades back.
- Manual input clears temporary states and starts an override window (default 30 minutes or
  until the next context change).
- Schedules and automation do not write their temporary values back into the user’s saved
  brightness.

### Reliability rules

- One serialized write queue per monitor; coalesce rapid changes; skip identical values.
- DDC writes use backoff and a small retry budget; never block the UI thread.
- Settings writes are atomic (temp file + replace) and versioned.
- Gamma changes keep the crash-recovery marker; update failures roll back.
- No network call blocks startup; optional checks run in the background.

## Feature backlog

| ID | Feature | Priority | Phase |
|---|---|---|---|
| F1 | Adaptive Engine foundation (context, rules, resolver, write queue) | P0 | 0 |
| F2 | Application-based profiles | P0 | 1 |
| F3 | Ambient-light adaptation | P0 | 2 |
| F4 | Workspace / docking detection | P1 | 3 |
| F5 | Multi-monitor color matching | P1 | 4 |
| F6 | Complete OSD replacement | P1 | 5 |
| F7 | Universal compatibility database | P1 | 5 |
| F8 | Remote API / Stream Deck / Home Assistant | P2 | 6 |
| F9 | Local AI rule assistant | P2 | 7 |
| F10 | Reliability/KPI hardening across phases | P0 | all |

## Implementation status

- **Phase 0 — Adaptive Engine foundation:** shipped in **v1.14.0**.
  - Delivered: context snapshot, foreground event watcher, adaptive rule/profile/target models,
    priority-based rule evaluator and per-monitor state resolver, coalescing display write queue,
    context/rules/resolved-state diagnostics, and unit tests.
  - Deferred to Phase 1: expressing the existing schedule/battery/idle automations as engine rules
    and adding the app/profile UI.

- **Phase 1 — Application-based profiles:** shipped in **v1.15.0**.
  - Delivered: debounced foreground detection, lock-screen pause, starter profiles and disabled
    starter rules, Profiles and Rules settings pages, per-display profile targets, "Learn from
    current state", manual override hold with banner, tray profile pinning, diagnostics rule
    preview, and tests for override, stacking, restore and locked contexts.
  - Follow-up: display power-off notification is deferred to the Phase 2 display/power work.

- **Phase 2 — Ambient-light adaptation:** shipped in **v1.16.0**.
  - Delivered: Windows `LightSensor` integration with no-op fallback when absent, manual room
    brightness fallback, per-display min/max/response curves, log-lux mapping, deadband
    hysteresis and EMA smoothing, Ambient settings page, lowest-priority layering beneath app
    profiles and schedules, diagnostics sensor/lux details, and unit tests for mapping,
    hysteresis, smoothing and per-monitor curves.

- **Phase 3 — Workspace / docking detection:** shipped in **v1.17.0**.
  - Delivered: stable topology signatures shared with context detection, named workspaces with
    per-display targets and link groups, Workspaces settings page with "Capture current setup"
    and editable signatures for dock/KVM remapping, debounced re-evaluation on display changes
    and wake, save-as-workspace prompt for unknown arrangements without overwriting settings,
    app-profile precedence over workspace defaults, diagnostics, and signature/unknown tests.

- **Phase 4 — Multi-monitor color matching:** shipped in **v1.18.0**.
  - Delivered: per-monitor calibration targets by hardware ID (Kelvin, gamma, optional contrast
    and reference brightness), DDC RGB-gain application when supported with gamma-ramp fallback,
    calibration composed into the gamma service without touching brightness, Calibration settings
    page with "Match to reference", persistence across restart and reapply after refresh/wake,
    HDR/10-bit/DDC fallback warnings in UI and Diagnostics, and calibration tests.

- **Phase 5 — Complete OSD replacement + compatibility database:** shipped in **v1.19.0**.
  - Delivered: per-monitor capability probe with timing and VCP gating, DDC brightness/contrast/
    color preset/input source/volume/power mode (all power actions require confirmation), RGB
    gain and safe brightness range handling, bundled embedded compatibility database keyed by
    hardware ID with DDC delay/retry/input/allowlist/quirk application, hash-verified optional
    database download in Updates with offline fallback, GitHub compatibility issue template,
    diagnostics probe/compatibility/control details, and parsing/matching/fallback tests.

- **Phase 6 — Remote API and integrations:** shipped in **v1.20.0**.
  - Delivered: disabled-by-default loopback-only HTTP API with bearer-token authentication,
    GET /v1/status, GET /v1/displays, POST /v1/set, POST /v1/profile, POST /v1/blackout, SSE
    /v1/events state stream, request validation, same manual-override semantics as the UI,
    blackout restore, Integration settings with port/token generation, PowerShell/curl/Home
    Assistant/Stream Deck examples, and tests for loopback binding, auth and command validation.

- **Phase 7 — Local AI rule assistant (optional):** shipped in **v1.21.0**.
  - Delivered: offline natural-language templates for common display requests, strict proposal
    schema validation, JSON preview with explicit Apply/Discard and Save, optional
    OpenAI-compatible provider config disabled by default with offline fallback, no AI in the
    automation hot path, Assistant settings page, and tests for example parsing, rejecting
    invalid rules and provider opt-in behavior.

- **Phase 8 — Hardware compatibility network and reliability hardening:** shipped in **v1.22.1**.
  - Delivered: expanded compatibility schema (brand/model/firmware/connection/color controls/test
    results), strict schema validation for bundled and downloaded databases with hash checks,
    redacted "Compatibility report" copy in Diagnostics, HDR/10-bit reporting via DisplayConfig,
    display power-off pause via `GUID_CONSOLE_DISPLAY_STATE` plus lock pause, dock-storm and
    precedence/reliability tests, hardware test matrix updates, and README feature refresh.

- **Phase 9 — Secure local-network and mobile control (optional):** shipped in **v1.23.0**.
  - Delivered: separate opt-in LAN listener (never started by default), HTTPS with a per-run
    self-signed certificate, one-time pairing codes, per-device token hashes with individual and
    bulk revocation, failed-attempt rate limiting/lockout, built-in mobile web page for status,
    brightness, profiles and blackout, audit log in Diagnostics, LAN-on banner, loopback API
    unchanged, and tests for pairing/expiry/revocation/rate-limit/TLS auth.

- **Phase 10 — Release-gate automation and KPI observability:** shipped in **v1.24.0**.
  - Delivered: startup-time and working-set/idle-CPU KPI tracking shown in Diagnostics,
    automated release-gate script (`scripts/release-gate.ps1`) checking version/README
    consistency, compatibility checksum, build, tests, publish and smoke, and cross-feature
    precedence/manual-override/paused-context reliability tests.

- **Phase 11 — HDR/SDR brightness management:** shipped in **v1.25.0**.
  - Delivered: HDR-aware brightness path selection (DDC/WMI preferred; Windows SDR white
    level on HDR displays without hardware brightness; explicit no-op with warning instead of
    ineffective overlay/gamma dimming on unsupported HDR), DisplayConfig SDR white-level
    get/set, gamma dimming disabled for HDR displays, Advanced HDR SDR brightness control with
    baseline restore, Diagnostics path/HDR warnings, and tests for mode selection/mapping/
    fallback warnings.

- **Phase 12 — Compatibility network expansion and automated validation:** shipped in **v1.26.0**.
  - Delivered: in-app compatibility probe runner producing a valid redacted compatibility
    database JSON submission with per-test PASS/SKIP results (brightness, DDC probe, contrast,
    color preset, input, volume, power, RGB gain, HDR, 10-bit), source/verified provenance fields
    applied to devices and shown in Diagnostics, `scripts/validate-compatibility.ps1` schema and
    checksum validation, CI validation step on every build/PR, updated bundled database (v3),
    and probe/provenance tests.

- **Phase 13 — Windows 11 native integration and Fluent flyout:** partially shipped in **v1.27.0**.
  - Delivered: borderless rounded Fluent-style quick panel anchored near the taskbar, Windows 11
    system backdrop/rounded-corner DWM attributes with solid fallback, high-contrast fallback,
    keyboard Escape/tab-cycle support, automation labels, and first-run onboarding covering
    sliders, presets, close-to-tray, hidden-icons/taskbar pinning and show/hide hotkey.
  - Deferred to the v2.0 UX/distribution gate: full light theme, optional MSIX/Store packaging.

- **Phase 14 — Multi-language support:** partially shipped in **v1.28.0**.
  - Delivered: embedded JSON localization catalog with English and Bahasa Melayu, live runtime
    language switching, system-language default with English fallback, localized main shell,
    sidebar navigation, quick panel, tray menu, onboarding, settings page headings and language
    selector, embedded-catalog completeness/fallback tests, and translation guide. Remaining for
    v2.0 polish: full translation of settings body/validation/diagnostics strings, installer/docs
    localization, and RTL layout checks.

- **Phase 15 — Automated hardware validation harness:** shipped in **v1.29.0**.
  - Delivered: deterministic simulated DDC/WMI display with configurable VCP capabilities,
    ranges, delays, failure injection, disconnect/reconnect and hot-plug behavior; scripted
    validation runner with retry/restore/contrast/volume/soak tests and JSON + Markdown matrix
    reports; opt-in `--lab-report` command and `scripts/hardware-lab.ps1` for real monitors that
    writes timestamped sanitized reports without destructive power actions; tests for simulator
    behavior, failure injection, fallback, report parsing/output; CI test suite includes the
    simulator suites.

## Phased roadmap

Each phase ships independently. A phase is only complete when its acceptance criteria, tests and
reliability gates pass.

---

### Phase 0 — Adaptive Engine foundation

**Status:** Shipped in v1.14.0 (engine foundation; automation migration continues in Phase 1).

**Goal:** Build the engine that later phases plug into, without changing the visible feature set.

**Deliverables**

- `ContextSnapshot` model (foreground process, fullscreen, power, idle, topology, time).
- `DisplayState` / `Profile` / `Rule` models with JSON persistence.
- `RuleEvaluator` and priority-based `StateResolver` with per-monitor merging.
- Central `DisplayWriteQueue` per monitor (coalesce, skip unchanged, retry/backoff, fade).
- Manual override state with expiry and restore stack.
- Unit tests for resolver precedence, merging and restore.
- A developer diagnostics view showing the active context and winning rules.

**Out of scope:** new end-user rules, ambient light, workspace detection, color matching.

**Acceptance criteria**

- Existing presets/schedules/battery/idle behavior remains stable while the engine owns context,\n  resolution and coalesced writes. Existing automation moves onto rules in Phase 1.
- No duplicate brightness writes when multiple inputs change together.
- Manual slider input wins and suspends automation for the configured period.
- All 80+ existing tests still pass; new resolver tests cover priority bands.

**Risks:** refactoring the large `MainViewModel`; mitigate by extracting services incrementally
and keeping behavior tests as a safety net.

**Effort:** 2–3 sessions.

---

### Phase 1 — Application-based profiles

**Status:** Shipped in v1.15.0 (display power-off detection deferred).

**Goal:** Adjust displays automatically when the foreground app changes.

**Scope**

- Foreground detection through `SetWinEventHook`, with debounce and fullscreen detection.
- User rules: process name, optional fullscreen-only, profile, priority, enabled.
- Built-in starter rules (disabled by default): coding, browsing, movie, gaming.
- Profile editor: per-monitor brightness/warmth/gamma, optional DDC controls.
- Manual override + rule preview in Diagnostics (“Why is my display at this level?”).
- Tray quick switch to pin a profile or return to auto.

**UX**

- New **Profiles** and **Rules** pages in the sidebar.
- “Learn from current state” creates a profile from the current per-monitor settings.
- Clear banner when a temporary app rule is active and how to override it.

**Acceptance criteria**

- VS Code foreground activates the coding profile within 500 ms.
- Closing the app restores the previous effective state.
- A manual slider change wins and holds until the context changes or the override expires.
- Rules never apply while the app is locked or the display is off.
- Tests cover matching, priority, temporary stacking and restore.

**Risks:** foreground hooks can fire rapidly; debounce and ignore own process. Fullscreen
detection varies by game; keep it optional.

**Effort:** 3–4 sessions.

---

### Phase 2 — Ambient-light adaptation

**Status:** Shipped in v1.16.0.

**Goal:** Match brightness to the room automatically.

**Scope**

- Windows light sensor via `Windows.Devices.Sensors.LightSensor` when available.
- Manual fallback: user-selectable “room brightness” level and per-monitor sensitivity curves.
- Per-monitor min/max mapping, deadband/hysteresis, smoothing (EMA) to avoid flicker.
- Ambient adaptation runs at the lowest automation priority so app/schedule rules can override.
- Sensor availability and last lux value shown in Diagnostics.

**Acceptance criteria**

- Bright room increases brightness and a dark room decreases it within 1–2 seconds.
- No oscillation at threshold boundaries (hysteresis test).
- Works with one or more monitors with different curves.
- Graceful no-op when no sensor exists; no polling loop.
- Unit tests for the mapping/smoothing function.

**Risks:** few desktops have ambient sensors; external sensor support is out of scope for this
phase.

**Effort:** 2–3 sessions.

---

### Phase 3 — Workspace / docking detection

**Status:** Shipped in v1.17.0.

**Goal:** Detect home/office/laptop-only setups and apply the right arrangement and defaults.

**Scope**

- Topology signature: sorted monitor hardware IDs + positions + resolutions + primary.
- User-named workspaces with display profile, link groups and base brightness/warmth.
- Apply on `WM_DISPLAYCHANGE` and hot-plug; debounce during docking storms.
- Workspace editor with “Capture current setup”.
- Conflict rule: workspace sets defaults; app profiles still win while foreground.

**Acceptance criteria**

- Docking and undocking selects the correct workspace within 1 second after the topology settles.
- Unknown topology does not overwrite existing settings; it surfaces a “save as workspace” prompt.
- Restores correctly after sleep/wake.
- Tests cover signature stability and unknown topology.

**Risks:** display IDs can change behind KVMs/docks; allow user remapping.

**Effort:** 2 sessions.

---

### Phase 4 — Multi-monitor color matching

**Status:** Shipped in v1.18.0.

**Goal:** Make mixed-brand monitors look consistent.

**Scope**

- Per-monitor calibration targets: white point (Kelvin), brightness, gamma, contrast.
- Apply via DDC color temperature/gain where supported, gamma ramps otherwise.
- “Match to reference” wizard: pick a reference display, tune the others, save profile.
- Per-monitor calibration profile saved by hardware ID.
- Clear warnings for HDR, 10-bit, or unsupported DDC controls.

**Acceptance criteria**

- User can match two monitors by eye without editing registry/gamma tools.
- Profiles survive restart and are reapplied after wake/hot-plug.
- Unsupported controls degrade gracefully and are reported in Diagnostics.
- Calibration does not fight brightness profiles (separation of color vs brightness).
- Tests for profile persistence and DDC/gamma fallback selection.

**Risks:** panel differences may make exact matching impossible; communicate limits and avoid
claiming colorimeter accuracy.

**Effort:** 4–6 sessions.

---

### Phase 5 — Complete OSD replacement + compatibility database

**Status:** Shipped in v1.19.0.

**Goal:** Put monitor controls and known-good quirk handling into one interface.

**Scope**

- DDC controls: brightness, contrast, color preset/temperature, input source, volume where
  supported, power mode with confirmation.
- Capability probe per monitor (VCP support, ranges, write timing).
- Bundled + downloadable compatibility database keyed by hardware ID:
  - supported VCPs, safe ranges, DDC delay, input-source values, known quirks.
- Community submission flow through a GitHub issue template; maintainers curate.
- Offline-first: bundled data always works; updates are optional and hash-verified.

**Acceptance criteria**

- Advanced controls are only enabled when the capability probe confirms support.
- Known quirks from the database are applied automatically (delays, retries, input values).
- No unsafe power-off action without explicit confirmation.
- Database update failure leaves the app functional.
- Tests cover database parsing, matching and fallback.

**Risks:** DDC behavior varies wildly; the database and safe defaults are the mitigation.

**Effort:** 4–6 sessions.

---

### Phase 6 — Remote API and integrations

**Status:** Shipped in v1.20.0.

**Goal:** Let local tools and devices control Lighter safely.

**Scope**

- Loopback-only REST API with token authentication:
  - `GET /v1/status`, `GET /v1/displays`, `POST /v1/set`, `POST /v1/profile`,
    `POST /v1/blackout`.
- WebSocket/SSE event stream for state changes.
- Keep the existing named pipe as the internal/local fallback.
- Stream Deck plugin and Home Assistant examples.
- Disabled by default; clear port/token settings and “local only” notice.

**Acceptance criteria**

- API cannot bind to a non-loopback interface.
- Requests without a token are rejected.
- Invalid commands never change displays.
- API actions use the same rule/override semantics as the UI.
- Tests for request validation and state changes.

**Risks:** local security; token + loopback + opt-in.

**Effort:** 3 sessions.

---

### Phase 7 — Local AI rule assistant (optional)

**Status:** Shipped in v1.21.0.

**Goal:** Let users describe automation in natural language, with human approval.

**Scope**

- “Make my monitors comfortable for coding after 8 PM” → proposed rule JSON.
- Preview diff, validation, and explicit approval before saving.
- Optional provider configuration; no cloud dependency for core behavior.
- Offline templates for common requests.
- Never in the hot path; AI failure does not affect automation.

**Acceptance criteria**

- Generated rules validate against the schema and never auto-apply without approval.
- Core app works fully with AI disabled and offline.
- Prompts/responses are not sent anywhere unless the user opts in.
- Tests cover schema validation and rejecting invalid generated rules.

**Risks:** unreliable generation; mitigate with strict schema validation and preview.

**Effort:** 2–3 sessions.

---

### Phase 8 — Hardware compatibility network and reliability hardening

**Status:** Shipped in v1.22.1.

**Goal:** Make existing features reliable together across real monitors, docks and USB-C setups, and grow the compatibility database into a maintained community asset.

**Scope**

- Expand the compatibility schema: monitor model, firmware, dock/USB-C path identity, supported
  VCPs, working brightness/color ranges, contrast/RGB-gain behavior, known hardware bugs and
  user-submitted test results.
- Automated validation for community submissions: issue template -> JSON PR validation in CI,
  with maintainer curation and per-entry provenance/version; redacted "Export compatibility
  report" from Diagnostics for easy submission.
- In-app compatibility test runner: probes VCPs, ranges and write timing, records pass/fail,
  and suggests a database entry without uploading anything automatically.
- Detect and report HDR and 10-bit desktop modes via DisplayConfig, plus display power-off and
  locked-session states, and pause automation reliably in those states.
- Full conflict/precedence test matrix across app profiles, workspaces, schedules, battery,
  idle, ambient, calibration and manual override; simulate dock storms, sleep/wake and crash
  recovery; enforce the reliability KPIs as CI/budget checks where practical.
- Keep offline-first behavior: bundled database always loads; updates remain explicit and
  hash-verified; no telemetry or cloud dependency.

**Acceptance criteria**

- A failed database update, malformed entry or unknown hardware ID never breaks startup or
  existing controls.
- Automated tests cover precedence conflicts, HDR/10-bit/display-off pause paths, dock storms,
  crash recovery and compatibility submission validation.
- A documented hardware test matrix (monitor + dock/connection + result) exists and is updated
  for each release.
- Diagnostics can explain active rules, workspace, calibration, compatibility quirks and why
  any display is at its current state.
- Database entries apply known delays, retries, safe ranges and input mappings automatically.

**Risks:** hardware coverage is expensive and fragmented; mitigate with community reports,
automated validation and conservative defaults.

**Effort:** 4–6 sessions, run in parallel with or immediately after Phase 6.

---

### Phase 9 — Secure local-network and mobile control (optional)

**Status:** Shipped in v1.23.0.

**Goal:** Let trusted phones and local tools control Lighter over the LAN without weakening
the loopback-only security of Phase 6.

**Scope**

- Keep the Phase 6 REST/SSE API loopback-only by default.
- Separate, explicit opt-in LAN listener with pairing (token/QR), per-device revocation, TLS or
  authenticated encrypted transport, rate limiting and lockout.
- Smartphone control via a local PWA/companion flow; Home Assistant and Stream Deck examples.
- Remote actions use the same rule/override semantics as the UI, with an audit log and a clear
  banner while remote access is enabled.
- No cloud account, no inbound tunnel requirement, and a one-click disable/revoke path.

**Acceptance criteria**

- LAN access is off by default and cannot bind to a non-loopback interface without explicit
  user opt-in.
- Unpaired, expired or revoked devices are rejected; failed auth attempts are rate-limited.
- Remote actions respect manual override, workspace/app precedence and safe power confirmation.
- Tests cover binding restrictions, pairing/token validation, revocation and command validation.

**Risks:** exposing a local service increases attack surface; mitigate with opt-in, pairing,
transport encryption and strict loopback-by-default tests.

**Effort:** 3–5 sessions after Phase 6.

---

### Phase 10 — Release-gate automation and KPI observability

**Status:** Shipped in v1.24.0.

**Goal:** Make the v2.0 release gate repeatable and measurable while keeping manual hardware validation explicit.

**Scope**

- Capture startup-to-interactive time, working set and idle CPU in Diagnostics against the roadmap targets.
- Provide `scripts/release-gate.ps1` to verify version/README consistency, compatibility checksums, build, tests, publish and smoke.
- Add automated precedence/override/paused-context reliability tests across the adaptive engine bands.
- Keep the real-hardware matrix and sleep/wake/HDR/10-bit sign-off as a manual v2.0 gate.

**Acceptance criteria**

- Release-gate script exits non-zero on version, checksum, build, test, publish or smoke failure.
- Diagnostics shows KPI values and targets.
- CI and local releases can run the same automated gate; manual hardware tasks stay documented in `docs/hardware-testing.md`.

**Effort:** 1 session.

---

### Phase 11 — HDR/SDR brightness management (Critical)

**Status:** Shipped in v1.25.0.

**Goal:** Make brightness controls reliable on HDR-enabled monitors and close the software-dimming gap on HDR surfaces.

**Scope**

- Detect HDR/SDR state per display (extend the existing DisplayConfig probe) and expose clear status in Displays, Calibration and Diagnostics.
- Use Windows DisplayConfig SDR white-level get/set APIs for HDR-enabled displays, alongside DDC/CI hardware brightness where supported; keep DDC backlight as the preferred path when available.
- HDR-aware fallback rules: never silently apply gamma/overlay dimming that Windows cannot render correctly on HDR content; report the limitation and offer the supported alternative.
- Per-display HDR brightness/white-level control in the Displays/Advanced UI, with restore and sleep/wake/hot-plug behavior.
- Integrate with workspaces, app profiles, calibration warnings and the compatibility database; add HDR-capable hardware checklist entries.

**Acceptance criteria**

- HDR-enabled displays show their state and use a supported brightness path; non-HDR behavior is unchanged.
- Brightness changes restore correctly after exit, sleep/wake and display reconnection.
- Unsupported/ambiguous HDR configurations degrade to DDC/CI or a clearly labeled no-op, never an invisible overlay.
- Tests cover mode selection, fallback decisions and restore logic; real HDR hardware validation is added to the v2.0 matrix.

**Effort:** 3–5 sessions.

---

### Phase 12 — Compatibility network expansion and automated validation

**Status:** Shipped in v1.26.0.

**Goal:** Turn the existing Phase 5/8 compatibility database into a growing, curated, verified network for real monitor, firmware and dock combinations.

**Scope**

- In-app compatibility probe/test runner that records VCP support, ranges, timing, HDR/10-bit state and pass/fail results and generates a redacted submission JSON.
- Issue-form -> JSON PR validation in CI with schema, checksum, duplicate and range checks; maintainer curation and provenance/verification badges.
- Expand entries for firmware revisions, dock/USB-C/KVM paths, working color/contrast/RGB-gain behavior and known bugs.
- Optional local-only diagnostic suggestions; no automatic upload and no telemetry.
- Keep offline bundled data as the source of truth when updates fail.

**Acceptance criteria**

- A submitted compatibility entry is validated automatically before merge.
- In-app probe output can be converted into a valid database entry without manual re-typing.
- Invalid or outdated updates never disable existing controls.
- Tests cover runner output, submission validation, provenance and fallback.

**Effort:** 2–4 sessions.

---

### Phase 13 — Windows 11 native integration and Fluent flyout

**Status:** Partially shipped in v1.27.0 (Fluent quick panel, high-contrast fallback, onboarding; light theme and MSIX packaging deferred to v2.0 polish).

**Goal:** Improve everyday UX on Windows 11 without depending on unsupported OS hooks.

**Scope**

- Confirm the public-API boundary: Windows 11 does not expose a public API for third-party pages in the system Quick Settings flyout; build a native Fluent/WinUI 3-style tray flyout (Mica/Acrylic, theme-aware, snap/DPI-aware) anchored to the notification-area icon instead.
- Optional packaged/MSIX path for Start menu, notifications and Store distribution; keep the portable/Inno installer path working.
- Keyboard navigation, screen-reader labels, reduced-motion and high-contrast support for the flyout and main window.
- Evaluate native toast/quick actions where they add value without duplicating the tray menu.
- UX simplification: first-run onboarding, progressive disclosure of advanced features, clear grouping of everyday vs expert controls, and discoverable undo/revert paths.

**Acceptance criteria**

- A first-time user can find brightness, presets and tray behavior without opening advanced pages; advanced features remain discoverable without overwhelming the main window.
- Onboarding explains close-to-tray, the tray icon/overflow location, and how to reopen Lighter.

- The flyout opens quickly from the tray on Windows 11, honors dark/light/high-contrast themes and DPI changes, and is fully keyboard accessible.
- No dependency on undocumented shell injection; uninstall leaves no shell changes behind.
- Existing portable and tray behaviors remain functional.

**Effort:** 3–5 sessions.

---

### Phase 14 — Multi-language support

**Status:** Partially shipped in v1.28.0 (en/ms shell, nav, quick panel, tray, onboarding, settings headings, runtime switch; full string coverage/RTL/docs localization deferred to v2.0 polish).

**Goal:** Make Lighter usable internationally with complete, validated localizations.

**Scope**

- Move UI strings, tray/menu text, diagnostics labels and validation messages into resource files with a runtime language selector and system-language default.
- Localize README/installer metadata and add a translation contribution guide; support fallback to English for missing keys.
- Validate resource completeness in CI; include RTL-safe layout checks where applicable.
- Start with a small set of complete languages rather than many partial ones.

**Acceptance criteria**

- Switching language updates the main window, settings, tray menu and dialogs without restart or with a clearly prompted restart.
- Missing translations fall back cleanly; CI fails on missing resource keys.
- Formatting, pluralization and date/number formats are locale-correct; tests cover resource loading and fallback.

**Effort:** 2–4 sessions.

---

### Phase 15 — Automated hardware validation harness

**Goal:** Establish repeatable reliability across monitor brands and connections, beyond unit tests and manual checklists.

**Scope**

- Mock/simulated DDC/WMI backend with configurable VCP support, ranges, failures, delays and hot-plug/disconnect events for CI integration tests.
- Self-hosted or opt-in lab runner for real monitors: scripted probe, brightness/contrast/input/volume tests, sleep/wake and dock-storm cycles; publish sanitized results to the hardware matrix.
- Soak/stress runs for write retries, crash recovery and gamma restoration; compare against KPI targets.
- HDR/SDR, 10-bit, Auto Color Management and GPU-driver test matrix; performance measurements (startup, RAM, idle CPU) and distribution checks (signed installer, updater/rollback, release notes, onboarding).
- Tie results to compatibility database entries and release-gate reports.

**Acceptance criteria**

- CI runs deterministic DDC/WMI failure-injection suites on every build.
- A physical-lab run produces a timestamped matrix report without manual spreadsheets, including HDR/10-bit/ACM and performance results.
- Regressions in timing, restore accuracy or write duplication fail the gate.
- Tests cover simulator behavior and result parsing; manual checklist remains for visual verification.

**Effort:** 4–6 sessions.

---

### v2.0 release gate — Universal Monitor Management

v2.0 is a release gate, not a new phase. It requires:
- **Real hardware matrix:** hundreds of monitor/dock/USB-C/KVM combinations recorded in `docs/hardware-testing.md` and tied to compatibility entries.
- **HDR correctness:** HDR, SDR, 10-bit, Windows Auto Color Management and different GPU drivers validated against Phase 11 paths and fallbacks.
- **Performance:** startup time, RAM and idle CPU measured against the KPI targets; regressions fail the gate.
- **UX simplification:** first-run onboarding, progressive disclosure and clear discovery of advanced features without overwhelming ordinary brightness users.
- **Distribution:** signed installer and portable exe, automatic update/rollback verification, release notes, onboarding copy and a clean uninstall.

All Phase 0–15 items complete or explicitly deferred, automated release gate passing, real-hardware matrix updated, and documentation refreshed. The next build remains Phase 12; reliability work (Phase 12/15 and the gate above) takes priority over adding more major features.

## Sequencing

```mermaid
flowchart LR
    P0[Phase 0 Engine] --> P1[Phase 1 App Profiles]
    P0 --> P2[Phase 2 Ambient]
    P0 --> P3[Phase 3 Workspaces]
    P1 --> P4[Phase 4 Color Matching]
    P0 --> P5[Phase 5 OSD + Compatibility DB]
    P1 --> P6[Phase 6 Remote API]
    P1 --> P7[Phase 7 AI Assistant]
    P5 --> P8[Phase 8 Compatibility + Reliability]
    P6 --> P9[Phase 9 Secure LAN + Mobile]
    P8 --> P10[Phase 10 Release-gate automation]
    P9 --> P10
    P10 --> P11[Phase 11 HDR/SDR management]
    P11 --> P12[Phase 12 Compatibility network]
    P10 --> P13[Phase 13 Windows 11 integration]
    P10 --> P14[Phase 14 Multi-language]
    P8 --> P15[Phase 15 Automated hardware harness]
    P11 --> V2[v2.0 Release Gate]
    P12 --> V2
    P13 --> V2
    P14 --> V2
    P15 --> V2
    P8 --> V2
    P9 --> V2
    P10 --> V2
```

Phase 8 compatibility/reliability work can run in parallel with Phase 6 and is required for
the v2.0 release gate. Phase 9 is optional and depends on Phase 6.

Phase 0 is mandatory. Phases 2 and 3 can run in parallel with 1 once the engine exists.

## Definition of done (every phase)

- Feature works on DDC, WMI and software-dim displays.
- Manual input wins and restores correctly.
- No flicker, no duplicate writes, no UI-thread DDC calls.
- Sleep/wake, hot-plug and crash restore are verified.
- Unit tests + UI smoke pass in CI.
- Diagnostics can explain the current state and why a rule won.
- Documentation and README updated.

## Reliability KPIs

| KPI | Target |
|---|---|
| Time to interactive window | < 800 ms |
| Idle CPU (no automation active) | < 0.5% |
| Memory (working set) | < 80 MB |
| Foreground rule latency | < 500 ms |
| Workspace apply after topology settles | < 1 s |
| Restore accuracy after sleep/crash | 100% |
| DDC write duplication | 0 |
| Startup network dependency | none (async only) |

## Test strategy

- Unit tests: rule matching, priority merging, manual override, hysteresis, solar, DB parsing.
- Integration tests: mock DDC backend with configurable failures; simulate app/power/hot-plug.
- UI smoke test in CI (`--smoke-test`).
- Hardware checklist expanded for each phase in `docs/hardware-testing.md`.
- Crash injection: kill during gamma/DDC/update and verify recovery.

## Open decisions

1. Should an app profile override a schedule by default? Current proposal: yes, via priority bands,
   with an option to invert.
2. Which ambient sensor API/fallback to support first?
3. Is color matching eye-balled only, or do we document colorimeter workflows?
4. Remote API port/token UX and whether to ship a Stream Deck plugin in-repo.
5. AI provider policy: disabled by default, local-first, explicit opt-in.

## Roadmap changelog

- 2026-12-14 — Initial roadmap at v1.13.0.
- 2026-12-14 — Phase 0 engine foundation shipped in v1.14.0.
- 2026-12-14 — Phase 1 application-based profiles shipped in v1.15.0.
- 2026-12-14 — Phase 2 ambient-light adaptation shipped in v1.16.0.
- 2026-12-14 — Phase 3 workspace and docking detection shipped in v1.17.0.
- 2026-12-14 — Phase 4 multi-monitor color matching shipped in v1.18.0.


- 2026-12-15 — v1.18.1 UI layout fixes (calibration fields, dark combos, sidebar scroll).
- 2026-12-15 — Phase 5 complete controls and compatibility database shipped in v1.19.0.
- 2026-12-15 — Phase 6 local REST API and SSE events shipped in v1.20.0.
- 2026-12-15 — Phase 7 optional AI rule assistant shipped in v1.21.0.
- 2026-12-15 — Phase 8 hardware compatibility and reliability hardening shipped in v1.22.1.
- 2026-12-15 — Phase 9 optional secure LAN and mobile control shipped in v1.23.0.
- 2026-12-15 — Phase 10 release-gate automation and KPI observability shipped in v1.24.0.
- 2026-12-15 — Added Phases 11–15 from the HDR/SDR, compatibility, Windows 11 integration, localization and hardware-testing review.
- 2026-12-15 — Phase 11 HDR/SDR brightness management shipped in v1.25.0.
- 2026-12-15 — Reliability-first focus folded into Phase 12/13/15 and the v2.0 gate without renumbering phases.
- 2026-12-15 — Phase 12 compatibility probe runner, provenance and automated validation shipped in v1.26.0.
- 2026-12-15 — Phase 13 Fluent quick panel, high-contrast fallback and first-run onboarding shipped in v1.27.0 (light theme/MSIX deferred).
- 2026-12-15 — Phase 14 localization foundation (en/ms shell, tray, quick panel, onboarding, live switch) shipped in v1.28.0.
- 2026-12-15 — Phase 15 simulated DDC/WMI harness and opt-in hardware lab report shipped in v1.29.0.
- 2026-12-15 — v1.22.1 canonical LF checksum hashing for compatibility database.

