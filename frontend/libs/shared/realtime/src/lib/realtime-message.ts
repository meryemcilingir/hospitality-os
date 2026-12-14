/**
 * The server's message envelope (realtime.md §3): every server → client message arrives on the hub method
 * {@link REALTIME_MESSAGE_METHOD} with its type, the read model's sequence (if any), when and in which correlation it
 * happened, and the type's data.
 */
export interface RealtimeEnvelope<TData = unknown> {
  readonly type: string;
  readonly sequence: number | null;
  readonly occurredAt: string;
  readonly correlationId: string | null;
  readonly data: TData;
}

/** Hub method of every server → client message (`OperationsHub.MessageMethod`). */
export const REALTIME_MESSAGE_METHOD = 'message';
