# Glossary

| Term | Meaning |
| --- | --- |
| Adjustment | An append-only audited change that corrects or annotates derived attendance without altering a raw scan. |
| Admin | An authorized user of the central management application. |
| Attendance session | A derived interval or state representing attendance, calculated from immutable scans and adjustments. |
| Card identifier | A normalized value read from a card, often a UID. It identifies a card but is not considered a secure secret. |
| Central server | The IIS-hosted ASP.NET Core application and its SQL Server database. |
| Conflict | A synchronization result indicating the same idempotency key was previously associated with materially different data. |
| Derived data | Rebuildable state calculated from raw scans and adjustments, such as check-in/check-out sessions. |
| Device time | The timestamp reported by the kiosk PC when the scan was observed, including its UTC offset. |
| Event ID | Globally unique identifier generated for one raw scan event. |
| Kiosk | The browser/PWA used by an operator or employee to see scan feedback. |
| Local API | Loopback-only HTTP/SignalR interface exposed by the reader service to the kiosk browser. |
| Pending event | A scan committed to reader SQLite but not yet acknowledged by the central server. |
| PC/SC | Standard smart-card interface used to communicate with compatible USB readers. |
| PWA | Progressive Web App; here, the installable offline-capable kiosk client. |
| Raw scan | Immutable evidence that a card was presented at a terminal at a reported time. |
| Reader service | The .NET Windows Service that accesses hardware, stores the durable queue, caches roster data, and synchronizes. |
| Roster | Site-scoped card-to-employee assignments cached for offline display and validation. |
| Server-received time | Trusted central timestamp captured when the server accepts a scan. |
| Site | Operational location to which terminals, employees, and policy may be scoped. |
| Terminal | Individually identified and credentialed kiosk PC/reader installation. |
| Terminal sequence | Strictly increasing local number assigned to scans by one terminal, used for ordering and idempotency. |
