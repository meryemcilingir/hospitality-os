import { PRODUCT_NAME, productTitle } from './product';

describe('productTitle', () => {
  it('is the product name alone for a page without a title of its own', () => {
    expect(productTitle()).toBe(PRODUCT_NAME);
    expect(productTitle('')).toBe(PRODUCT_NAME);
  });

  it('puts the page title after the product name', () => {
    expect(productTitle('Live demo')).toBe(`${PRODUCT_NAME} — Live demo`);
  });
});
