# Kiosk PWA design

**State:** Target design; PWA shell implemented

## 1. Purpose

`Attendance.Kiosk` is a touch-first Blazor WebAssembly PWA that displays immediate scan feedback and device health. It continues to launch after installation when the central server is unavailable. It communicates primarily with the local reader service; it does not own authoritative pending events.

## 2. Design priorities

1. Scan feedback dominates the screen.
2. Local durability status is never confused with central synchronization.
3. The normal employee path requires no interaction beyond presenting a card.
4. Offline behavior is first-class, not an error modal.
5. Recovery steps are understandable to a nontechnical operator.
6. Personal information shown at a public kiosk is minimized.

## 3. Screen states

### Starting

- Loading cached application.
- Locating reader service.
- Negotiating protocol and pairing.
- Loading local status/roster version.

### Ready

- Large “Tap card” prompt.
- Reader connected indicator.
- Central online/offline indicator.
- Pending count/oldest age shown unobtrusively to operator.

### Processing

- Brief noncommittal scan animation/message.
- Must not claim recorded until SQLite commit response/event arrives.

### Locally recorded / synchronized

- Employee display name or privacy-approved identifier.
- Local occurrence time.
- Explicit “Saved on this kiosk” and either “Synchronized” or “Waiting for network.”
- Auto-return to Ready after an accessible configurable interval.

### Unknown/rejected/conflict

- Safe, nontechnical headline.
- Whether the scan was still saved locally.
- Operator action or reference code.
- Never display full card identifier.

### Service/reader/storage unavailable

- Full-screen blocking state when scans cannot be durably stored.
- Distinguish browser-to-service, reader, and storage faults.
- Provide retry and approved support instructions.

## 4. Local connection lifecycle

```mermaid
stateDiagram-v2
    [*] --> Discovering
    Discovering --> Pairing: Service reachable
    Pairing --> Ready: Compatible and authorized
    Ready --> Degraded: Central offline or roster stale
    Degraded --> Ready: Recovered
    Ready --> Disconnected: Service lost
    Degraded --> Disconnected: Service lost
    Disconnected --> Discovering: Retry
    Pairing --> UpgradeRequired: Protocol incompatible
```

The kiosk requests a status snapshot after every reconnect before accepting streamed events. Sequence/local event IDs prevent duplicate visual notifications.

## 5. Offline storage boundary

The PWA service worker caches application assets. Browser storage may retain UI preferences, pairing metadata where safe, and recent non-authoritative presentation state. It must not be the only copy of a recorded scan or terminal credential.

Service-worker updates need an explicit user-safe activation strategy. Do not activate a breaking kiosk version while the local service is incompatible.

## 6. Loopback protocol

Current reader endpoints:

- `GET /health/live`
- `GET /api/v1/reader/status`
- SignalR `/hubs/card-events`

Target additions:

- Protocol/version capabilities.
- Pairing start/complete/session refresh.
- Rich readiness and queue/roster status.
- Current/recent locally recorded outcomes for reconnect recovery.
- Read-only card-event stream for paired clients.

All calls use approved loopback HTTPS and pairing authorization before production. Allowed origins are exact configuration values, not wildcards.

## 7. Privacy

- Default success display uses first name plus last initial or organization-approved equivalent.
- Clear personal results quickly.
- Unknown-card state masks identifier.
- No attendance history or administrative detail is available without authenticated admin navigation outside the kiosk surface.
- Avoid browser analytics containing employee/card data.

## 8. Accessibility and physical UX

- Large type and touch targets suitable for standing use.
- High contrast and reduced-motion support.
- Success/failure conveyed by words, icon, and optional sound—not color alone.
- Announce scan result using an ARIA live region without repeating rapidly.
- Provide visible focus and full keyboard operation for operator controls.
- Audio/haptic feedback is optional/configurable and never the sole signal.

## 9. Current implementation delta

Implemented: standalone net10.0 PWA template, asset service worker, manifest, shared contract reference. Not implemented: kiosk design screens, local HTTP/SignalR client, pairing, protocol compatibility, roster usage, IndexedDB preferences/state, update strategy, privacy clearing, diagnostics, accessibility/browser tests.

## 10. Required browser scenarios

- First install online, subsequent launch offline.
- Service unavailable at startup, then starts.
- Reader disconnect/reconnect.
- Central disconnect before/during/after scan.
- Browser refresh immediately after local commit.
- Duplicate event notification after reconnect.
- Stale/expired roster.
- Kiosk/service protocol mismatch.
- Service-worker update with compatible and incompatible local service.
- Allowed versus malicious origin.
- Keyboard/screen reader/zoom/reduced motion.
