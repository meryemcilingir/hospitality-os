# shared-realtime

One SignalR connection per app session (`RealtimeConnection`, frontend-architecture.md §4): status signal for the
shell indicator, SignalR's automatic reconnect plus full restarts with backoff, `on(method, handler)` for stores and
`onReconnected(callback)` for their resync. Apps provide `REALTIME_OPTIONS` (hub URL, access token factory).
