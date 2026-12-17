import {
  EnvironmentProviders,
  Injectable,
  inject,
  makeEnvironmentProviders,
  provideAppInitializer,
} from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { PRODUCT_NAME, productTitle } from '@hos/shared/util';

/**
 * Every page's tab title starts with the product name ({@link PRODUCT_NAME}); a route's own `title` (e.g. "Live demo")
 * follows it. Routes never spell the product name themselves.
 */
@Injectable()
export class ProductTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const title = productTitle(this.buildTitle(snapshot));
    this.title.setTitle(title);
    this.meta.updateTag({ property: 'og:title', content: title });
  }
}

/**
 * The product name in the document head: `<title>`, `application-name` and Open Graph `og:site_name` / `og:title`,
 * all from {@link PRODUCT_NAME} (index.html carries no name). Set when the app starts, before the first navigation.
 */
export function provideProductIdentity(): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: TitleStrategy, useClass: ProductTitleStrategy },
    provideAppInitializer(() => {
      const meta = inject(Meta);
      inject(Title).setTitle(PRODUCT_NAME);
      meta.updateTag({ name: 'application-name', content: PRODUCT_NAME });
      meta.updateTag({ property: 'og:site_name', content: PRODUCT_NAME });
      meta.updateTag({ property: 'og:title', content: PRODUCT_NAME });
    }),
  ]);
}
