# Kiosk PWA design

**State:** Touch-first implementation present; kiosk Playwright smoke QA passed; browser security/accessibility validation pending
**Last reviewed:** 2026-08-10

## 1. Purpose

`Attendance.Kiosk` is a Blazor WebAssembly PWA for a public check-in station. It renders immediate local-versus-central status and talks to the loopback reader service. The reader service—not browser storage—is the authoritative offline queue.

## 2. Current implementation

- `wwwroot/manifest.webmanifest` and published service-worker assets make the app installable and cacheable for offline launch.
- `Home.razor` is a compact Radzen-based touch surface with a card-tap hero, status strip, feedback card, manual-entry panel, roster sync/status controls, privacy-masked names, live announcements, and blocking states.
- `KioskSession` models startup/discovery/ready/degraded/unavailable/upgrade states, polls status every configured interval (default ten seconds), listens to SignalR with automatic reconnect, deduplicates event IDs, and resets scan feedback after seven seconds.
- `ReaderServiceClient` calls the reader service at `Kiosk:ReaderServiceUrl` (default `http://127.0.0.1:47621/`) for status, roster, roster-sync, and manual-entry operations and connects to `/hubs/card-events`.
- `Kiosk:TestMode=true` selects an in-memory `TestReaderServiceClient` with sample employees and simulated synchronized outcomes. It is a UI test seam and does not exercise the Windows worker.
- The current Playwright smoke run passed at 1024x768 and 375x812 with locale switching/persistence (`en`, `zh-TW`, `ja-JP`), manual roster search/check-in, simulated card, roster sync, privacy masking, ARIA live feedback, dialog semantics/focus, and zero console errors. The run also validated the localized rerender/live-announcement path after the Radzen service-registration and stale CSS-reference fixes.

## 3. Screen states

### Starting/discovering

The app loads its cached assets, requests `/api/v1/reader/status`, loads the active local roster, and starts the SignalR listener. A protocol version newer than `Kiosk:SupportedProtocolVersion` enters `UpgradeRequired`.

### Ready/degraded

The primary action is “Tap your card.” The status strip separately reports reader, central, queue, and roster. A central outage or stale roster is `Degraded` while local reader/storage remain usable.

### Processing and feedback

The kiosk shows “Saving your attendance” while the reader commits. A `CardPresentedMessage` is accepted as recorded only when `IsStoredLocally=true`; local feedback distinguishes synchronized from saved/waiting-for-network. Unknown cards, rejected/conflict/failure outcomes use words, icons, and safe messages without exposing the full identifier.

### Manual entry

The operator can open “Manual entry,” search active cached roster assignments by name/team/card, select an employee, and choose Check in or Check out. The reader service writes a durable manual queue row before returning local success; central upload is separate and may remain pending.

### Blocking states

Service unavailable, reader unavailable, storage unavailable, and protocol mismatch show a blocking retry state outside test mode. The kiosk does not claim a scan was saved when the service cannot confirm durable storage.

## 4. Local connection lifecycle

```mermaid
stateDiagram-v2
    [*] --> Discovering
    Discovering --> Ready: service/storage/reader compatible
    Discovering --> Degraded: central offline or roster stale
    Discovering --> ServiceUnavailable: loopback failure
    Discovering --> StorageUnavailable: SQLite not ready
    Discovering --> ReaderUnavailable: adapter disconnected
    Discovering --> UpgradeRequired: protocol too new
    Ready --> Degraded: central offline or roster stale
    Degraded --> Ready: status recovers
    Ready --> Disconnected: SignalR/service lost
    Degraded --> Disconnected: SignalR/service lost
    Disconnected --> Discovering: refresh/reconnect
```

The status poll and SignalR reconnect callback refresh status and roster. Event IDs are de-duplicated in the current circuit; reconnect history/recent-outcome replay is not implemented.

## 5. Offline storage boundary

The service worker caches application assets only. The current kiosk does not use IndexedDB for scans, roster authority, or terminal credentials. All recorded scan/manual durability and retry state belong to reader SQLite; refreshing/restarting the browser cannot remove those rows. A browser restart can lose transient feedback and the in-memory event-ID set, so the local service must eventually provide a safe recent-outcome/replay surface if reconnect UX requires it.

## 6. Loopback protocol

Current reader calls:

| Method/path | Purpose |
| --- | --- |
| `GET /health/live` | Host liveness |
| `GET /api/v1/reader/status` | Reader/storage/queue/central/roster snapshot |
| `GET /api/v1/reader/roster?search=&limit=` | Active local roster search |
| `POST /api/v1/reader/roster/sync` | Request a roster refresh |
| `POST /api/v1/reader/manual-attendance` | Queue manual check-in/out (alias `/manual-entry`) |
| `GET /hubs/card-events` | SignalR `cardPresented` stream |

`POST /api/v1/reader/test/cards` exists only when worker `CardReader:Mode=Test`; it is not called by the production kiosk. CORS and reader middleware allow only exact configured origins/hosts. Pairing currently consists of an optional static `X-Reader-Pairing-Token` required on `/api/v1/reader` and SignalR paths; the current kiosk HTTP and SignalR clients do not send that header, so enabling it requires a client update. Loopback HTTPS, short-lived pairing/session authorization, and event audience restriction are release blockers.

## 7. Privacy and accessibility

- Card-event success uses first name plus last initial via `PrivacyMaskFor`; the reader message carries a masked card identifier.
- Feedback clears after seven seconds and is announced through an ARIA live region.
- Status is expressed by text/icon and color; controls have labels, visible focus, keyboard handlers, and large touch targets.
- Public screens do not expose attendance history or full card IDs.
- WCAG 2.2 AA browser/assistive-technology review, reduced-motion verification, and managed kiosk policy validation have not yet run.

`KioskLocalizer` and the language picker cover English (`en`), Traditional Chinese (`zh-TW`), Japanese (`ja-JP`), browser-language fallback, and a user-selectable `localStorage` preference. Playwright verified `en`/`zh-TW`/`ja-JP` switching and persistence at both target viewports, plus localized rerender and live announcements. The home/status surface is localized, while `ScanFeedback` and `ManualEntryPanel` still contain hard-coded English strings. Browser-default fallback, full translation/text-fit coverage, offline/reconnect behavior, authenticated admin browser/axe/screen-reader review, real reader hardware, and loopback HTTPS remain unverified.

## 8. Current gaps and required scenarios

- First install/refresh while central or reader is unavailable, then recovery.
- Reader disconnect/reconnect, central disconnect during a local commit, duplicate SignalR delivery, and protocol mismatch.
- Browser restart immediately after local commit; no pending event may be lost.
- Roster stale/expired/empty, unknown card, local storage failure, and manual-entry validation.
- Malicious origin/unauthorized loopback and SignalR client tests.
- Playwright/axe keyboard, screen reader, contrast, zoom, reduced-motion, and real-device touch tests.
- Service-worker update activation/rollback compatible with reader protocol.
