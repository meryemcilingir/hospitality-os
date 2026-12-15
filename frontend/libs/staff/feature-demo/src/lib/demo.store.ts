import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Api, createDemoSandbox } from '@hos/shared/api-client';
import { DemoSandbox, readDemoSandbox, writeDemoSandbox } from '@hos/shared/auth';
import { firstValueFrom } from 'rxjs';

/** Why a sandbox could not be started, in the visitor's terms. */
export type DemoStartFailure = 'limited' | 'unavailable' | 'generic';

const MINUTE = 60_000;

/**
 * The visitor's demo sandbox (task 2.10): started with one click, kept in this browser (the token opens it and never
 * leaves the browser except as the `X-Demo-Token` header), checked against the API, reset on request. The panels of the
 * demo shell read the same stored sandbox to sign in as their role.
 */
@Injectable({ providedIn: 'root' })
export class DemoStore {
  private readonly api = inject(Api);
  private readonly http = inject(HttpClient);
  private readonly storage = inject(DOCUMENT).defaultView?.localStorage;

  readonly sandbox = signal<DemoSandbox | null>(readDemoSandbox(this.storage));
  readonly busy = signal(false);
  readonly failure = signal<DemoStartFailure | null>(null);

  /** Now, to the minute; the shell ticks it. */
  readonly now = signal(Date.now());

  /** Whole minutes until the sandbox resets (0 when it has). */
  readonly minutesLeft = computed(() => {
    const sandbox = this.sandbox();
    return sandbox ? Math.max(0, Math.ceil((Date.parse(sandbox.expiresAt) - this.now()) / MINUTE)) : 0;
  });

  readonly expired = computed(() => this.sandbox() !== null && this.minutesLeft() === 0);

  tick(): void {
    this.now.set(Date.now());
  }

  /** Starts a new sandbox (both hotels cloned on the server, about a second). */
  async start(): Promise<boolean> {
    this.busy.set(true);
    this.failure.set(null);
    try {
      const created = await this.api.invoke(createDemoSandbox);
      this.remember({
        id: created.id,
        token: created.token,
        expiresAt: created.expiresAt,
        hotel: created.hotel,
        sibling: created.sibling,
      });
      return true;
    } catch (error) {
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      this.failure.set(status === 429 ? 'limited' : status === 503 ? 'unavailable' : 'generic');
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  /** Whether the stored sandbox still exists on the server; forgets it otherwise. */
  async verify(): Promise<boolean> {
    const sandbox = this.sandbox();
    if (!sandbox) {
      return false;
    }

    try {
      await firstValueFrom(
        this.http.get(`/api/demo/sandboxes/${sandbox.id}`, { headers: { 'X-Demo-Token': sandbox.token } }),
      );
      return true;
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.remember(null);
        return false;
      }
      return true; // Network trouble: keep it; the panels will tell.
    }
  }

  /** "Reset now": the sandbox is deleted on the server and a new one starts. */
  async reset(): Promise<boolean> {
    const sandbox = this.sandbox();
    if (sandbox) {
      try {
        await firstValueFrom(
          this.http.delete(`/api/demo/sandboxes/${sandbox.id}`, { headers: { 'X-Demo-Token': sandbox.token } }),
        );
      } catch {
        // Gone already or unreachable: it expires on its own.
      }
    }

    // Replaced only once the new sandbox exists, so the shell never sees "no sandbox" in between.
    const started = await this.start();
    if (!started) {
      this.remember(null);
    }
    return started;
  }

  private remember(sandbox: DemoSandbox | null): void {
    writeDemoSandbox(this.storage, sandbox);
    this.sandbox.set(sandbox);
    this.tick();
  }
}
