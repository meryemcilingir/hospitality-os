import { Directive, effect, inject, input, TemplateRef, ViewContainerRef } from '@angular/core';
import { AuthStore } from './auth.store';

/**
 * Renders its template only when the user holds the permission (or all of the permissions) in the current context:
 * `*hosHasPermission="'folio.view'"`, `*hosHasPermission="['hk.tasks.assign', 'hk.board.view']; else readOnly"`.
 * A convenience for the UI — the API is the enforcement (frontend-architecture.md §5).
 */
@Directive({ selector: '[hosHasPermission]' })
export class HasPermissionDirective {
  readonly hosHasPermission = input.required<string | readonly string[]>();
  readonly hosHasPermissionElse = input<TemplateRef<unknown> | null>(null);

  private readonly auth = inject(AuthStore);
  private readonly template = inject(TemplateRef);
  private readonly container = inject(ViewContainerRef);
  private rendered: TemplateRef<unknown> | null = null;

  constructor() {
    effect(() => {
      const required = this.hosHasPermission();
      const granted = this.auth.permissionSet();
      const allowed = typeof required === 'string' ? granted.has(required) : required.every((p) => granted.has(p));
      const next = allowed ? this.template : this.hosHasPermissionElse();

      if (next !== this.rendered) {
        this.container.clear();
        if (next) {
          this.container.createEmbeddedView(next);
        }
        this.rendered = next;
      }
    });
  }
}
