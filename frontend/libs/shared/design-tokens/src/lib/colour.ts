/** Colour helpers for the tenant accent check (WCAG 2.2 relative luminance and contrast ratio). Pure functions. */

export interface Rgb {
  readonly r: number;
  readonly g: number;
  readonly b: number;
}

const HEX = /^#([0-9a-f]{6})$/i;

/** Parses `#RRGGBB` (the only form a tenant accent may take); anything else is `null`. */
export function parseHex(value: string): Rgb | null {
  const match = HEX.exec(value.trim());
  if (!match?.[1]) {
    return null;
  }

  const n = Number.parseInt(match[1], 16);
  return { r: (n >> 16) & 0xff, g: (n >> 8) & 0xff, b: n & 0xff };
}

export function toHex({ r, g, b }: Rgb): string {
  return `#${[r, g, b].map((channel) => Math.round(channel).toString(16).padStart(2, '0')).join('')}`.toUpperCase();
}

/** Mixes `colour` towards `target` by `amount` (0…1) in sRGB, like CSS `color-mix(in srgb, …)`. */
export function mix(colour: Rgb, target: Rgb, amount: number): Rgb {
  const channel = (from: number, to: number) => from + (to - from) * amount;
  return { r: channel(colour.r, target.r), g: channel(colour.g, target.g), b: channel(colour.b, target.b) };
}

/** WCAG relative luminance. */
export function luminance({ r, g, b }: Rgb): number {
  const linear = (channel: number) => {
    const c = channel / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * linear(r) + 0.7152 * linear(g) + 0.0722 * linear(b);
}

/** WCAG contrast ratio, 1…21. */
export function contrast(a: Rgb, b: Rgb): number {
  const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number];
  return (light + 0.05) / (dark + 0.05);
}
