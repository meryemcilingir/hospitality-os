import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Meta, Title } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { PRODUCT_NAME } from '@hos/shared/util';
import { provideProductIdentity } from './product-identity';

@Component({ template: '' })
class BlankPage {}

describe('provideProductIdentity', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'plain', component: BlankPage },
          { path: 'demo', component: BlankPage, title: 'Live demo' },
        ]),
        provideProductIdentity(),
      ],
    });
  });

  it('names_the_product_in_the_head_when_the_app_starts', async () => {
    await RouterTestingHarness.create();
    const meta = TestBed.inject(Meta);

    expect(TestBed.inject(Title).getTitle()).toBe(PRODUCT_NAME);
    expect(meta.getTag('name="application-name"')?.content).toBe(PRODUCT_NAME);
    expect(meta.getTag('property="og:site_name"')?.content).toBe(PRODUCT_NAME);
  });

  it('titles_a_page_without_its_own_title_with_the_product_name', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/demo');
    await harness.navigateByUrl('/plain');

    expect(TestBed.inject(Title).getTitle()).toBe(PRODUCT_NAME);
  });

  it('puts_a_page_title_after_the_product_name', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/demo');

    expect(TestBed.inject(Title).getTitle()).toBe(`${PRODUCT_NAME} — Live demo`);
    expect(TestBed.inject(Meta).getTag('property="og:title"')?.content).toBe(`${PRODUCT_NAME} — Live demo`);
  });
});
