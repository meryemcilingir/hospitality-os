/**
 * State of the realtime connection as the UI shows it (frontend-architecture.md §4). Shared by the realtime service
 * (data-access) and the status indicator (ui), which may not depend on each other.
 */
export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';
