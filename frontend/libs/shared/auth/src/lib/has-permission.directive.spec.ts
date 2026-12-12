import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { patchState } from '@ngrx/signals';
import { unprotected } from '@ngrx/signals/testing';
import { AuthStore } from './auth.store';
import { HasPermissionDirective } from './has-permission.directive';

@Component({
  imports: [HasPermissionDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span id="single" *hosHasPermission="'folio.view'">folio</span>
    <span id="all" *hosHasPermission="['folio.view', 'hk.board.view']; else denied">both</span>
    <ng-template #denied><span id="denied">no access</span></ng-template>
  `,
})
class HostComponent {}

describe('HasPermissionDirective', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  it('permission_changes_show_and_hide_the_template_live', async () => {
    const auth = TestBed.inject(AuthStore);
    const fixture = TestBed.createComponent(HostComponent);
    const element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();

    expect(element.querySelector('#single')).toBeNull();
    expect(element.querySelector('#denied')).not.toBeNull();

    patchState(unprotected(auth), { permissions: ['folio.view'] });
    await fixture.whenStable();
    expect(element.querySelector('#single')?.textContent).toBe('folio');
    expect(element.querySelector('#all')).toBeNull();

    patchState(unprotected(auth), { permissions: ['folio.view', 'hk.board.view'] });
    await fixture.whenStable();
    expect(element.querySelector('#all')).not.toBeNull();
    expect(element.querySelector('#denied')).toBeNull();

    patchState(unprotected(auth), { permissions: [] });
    await fixture.whenStable();
    expect(element.querySelector('#single')).toBeNull();
    expect(element.querySelector('#denied')).not.toBeNull();
  });
});
