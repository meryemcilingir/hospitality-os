# HospitalityOS v0.1 — Design System

**Theme:** Warm Neutral / Operational  
**Stack:** Angular + Angular Material 3 + Tailwind CSS v4  
**Language:** English UI  
**Principle:** Color = meaning.

This is the implementation reference for screens 00, 05, 06 and subsequent v0.1 screens. Written tokens take precedence over illustrative mockups.

## 1. CSS variables — `src/styles/design-tokens.css`

### Light

```css
:root {
  color-scheme: light;
  --font-brand: "Cormorant Garamond", Georgia, serif;
  --font-ui: "IBM Plex Sans", system-ui, sans-serif;
  --font-data: "IBM Plex Mono", ui-monospace, monospace;

  --font-weight-regular: 400;
  --font-weight-medium: 500;
  --font-weight-semibold: 600;
  --font-weight-bold: 700;
  --text-xs: 12px;
  --leading-xs: 16px;
  --text-sm: 13px;
  --leading-sm: 18px;
  --text-base: 14px;
  --leading-base: 20px;
  --text-md: 16px;
  --leading-md: 24px;
  --text-lg: 20px;
  --leading-lg: 28px;
  --text-xl: 24px;
  --leading-xl: 32px;
  --text-2xl: 32px;
  --leading-2xl: 40px;

  /* Neutral surfaces */
  --color-bg: #F6F2EB;
  --color-surface: #FFFFFF;
  --color-surface-subtle: #FBF8F3;
  --color-surface-raised: #FFFFFF;
  --color-surface-hover: #F0ECE5;
  --color-surface-selected: #EAE5DD;
  --color-surface-disabled: #EEEAE4;
  --color-sidebar: #F6F2EB;
  --color-header: #FBF8F3;
  --color-overlay: rgb(31 31 31 / 40%);

  /* Text and borders */
  --color-text-primary: #1F1F1F;
  --color-text-secondary: #5E5A54;
  --color-text-muted: #6C675F;
  --color-text-disabled: #A39E96;
  --color-text-inverse: #FFFFFF;
  --color-border: #E3DED6;
  --color-border-strong: #C6C0B7;
  --color-border-control: #8A847A;
  --color-divider: #EAE4DB;

  /* Brand and tenant accent */
  --color-brand: #1F1F1F;
  --color-tenant-accent: #2A3038;
  --color-tenant-accent-hover: #171B20;
  --color-tenant-accent-active: #111418;
  --color-tenant-on-accent: #FFFFFF;
  --color-accent: var(--color-tenant-accent);
  --color-accent-hover: var(--color-tenant-accent-hover);
  --color-accent-active: var(--color-tenant-accent-active);
  --color-on-accent: var(--color-tenant-on-accent);
  --color-focus: var(--color-tenant-accent);

  /* Occupancy - neutral */
  --color-occupancy-vacant: #6B6862;
  --color-occupancy-vacant-bg: #FBF8F3;
  --color-occupancy-occupied: #414141;
  --color-occupancy-occupied-bg: #EFEEEB;
  --color-occupancy-due-in: #595959;
  --color-occupancy-due-in-bg: #F1EFEB;
  --color-occupancy-due-out: #595959;
  --color-occupancy-due-out-bg: #F1EFEB;

  /* Cleanliness */
  --color-clean-dirty: #8F5918;
  --color-clean-dirty-indicator: #B77B3F;
  --color-clean-dirty-bg: #F7EDDF;
  --color-clean-cleaning: #245FA8;
  --color-clean-cleaning-indicator: #2F7DD1;
  --color-clean-cleaning-bg: #EAF1FA;
  --color-clean-clean: #2A744A; /* text: ≥ 4.8:1 on every room-cell background (was #2E7D4F, 4.3:1 on occupied) */
  --color-clean-clean-indicator: #2E7D4F;
  --color-clean-clean-bg: #EDF5EE;
  --color-clean-inspected: #1B5E3A;
  --color-clean-inspected-indicator: #1B5E3A;
  --color-clean-inspected-bg: #E6F0E8;

  /* Operational serviceability */
  --color-ops-in-service: #595959;
  --color-ops-in-service-bg: #F1EFEB;
  --color-ops-ooo: #B42328;
  --color-ops-ooo-indicator: #C62828;
  --color-ops-ooo-bg: #FBE8E7;
  --color-ops-ooo-border: #E4AAA7;
  --color-ops-oos: #596371;
  --color-ops-oos-indicator: #6B7280;
  --color-ops-oos-bg: #EEF0F2;
  --color-ops-oos-border: #CDD2D8;

  /* Privacy */
  --color-privacy-none: #696969;
  --color-privacy-none-bg: #F1EFEB;
  --color-privacy-dnd: #7040AA;
  --color-privacy-dnd-indicator: #7A4CC2;
  --color-privacy-dnd-bg: #F2EBFA;
  --color-privacy-mur: #006C78;
  --color-privacy-mur-indicator: #009BA8;
  --color-privacy-mur-bg: #E4F5F5;

  /* Feedback */
  --color-danger: #B42328;
  --color-danger-hover: #921C20;
  --color-danger-bg: #FBE8E7;
  --color-danger-border: #E4AAA7;
  --color-on-danger: #FFFFFF;
  --color-warning: #8F5918;
  --color-warning-bg: #FFF1D9;
  --color-warning-border: #DFC18A;
  --color-success: #1B5E3A;
  --color-success-bg: #EAF3EC;
  --color-success-border: #B4D3BB;
  --color-info: #245FA8;
  --color-info-bg: #EAF1FA;
  --color-info-border: #B9CCE6;
  --color-overdue: var(--color-danger);
  --color-overdue-bg: var(--color-danger-bg);
  --color-sla-breach: var(--color-danger);
  --color-sla-breach-bg: var(--color-danger-bg);

  /* Connection (--color-live: 5.0:1 on --color-success-bg, AA for 12px status text) */
  --color-live: #2A744A;
  --color-reconnecting: #8F5918;
  --color-offline: #B42328;

  /* Skeleton */
  --color-skeleton: #E9E5DE;
  --color-skeleton-highlight: #F3F0EB;

  /* Spacing */
  --space-0: 0px;
  --space-1: 4px;
  --space-2: 8px;
  --space-3: 12px;
  --space-4: 16px;
  --space-5: 20px;
  --space-6: 24px;
  --space-8: 32px;
  --space-10: 40px;
  --space-12: 48px;
  --space-16: 64px;

  --radius-none: 0px;
  --radius-sm: 4px;
  --radius-md: 6px;
  --radius-lg: 6px;
  --radius-xl: 6px;
  --radius-pill: 999px;
  --border-width: 1px;
  --sidebar-width: 216px;
  --sidebar-collapsed-width: 64px;
  --header-height: 56px;
  --mobile-nav-height: 64px;
  --control-height-sm: 28px;
  --control-height-md: 36px;
  --control-height-lg: 44px;
  --touch-target-min: 44px;
  --table-row-height: 40px;
  --room-card-min-width: 72px;
  --room-card-min-height: 72px;
  --room-card-gap: 4px;
  --room-state-stripe: 3px;
  --icon-size-xs: 14px;
  --icon-size-sm: 16px;
  --icon-size-md: 20px;
  --icon-size-lg: 24px;
  --duration-fast: 120ms;
  --duration-normal: 180ms;
  --duration-slow: 240ms;
  --ease-standard: cubic-bezier(0.2, 0, 0, 1);
  --z-base: 0;
  --z-sticky: 10;
  --z-header: 20;
  --z-dropdown: 30;
  --z-overlay: 40;
  --z-drawer: 50;
  --z-dialog: 60;
  --z-toast: 70;
  --z-tooltip: 80;

  --shadow-none: none;
  --shadow-sm: 0 1px 2px rgb(0 0 0 / 4%);
  --shadow-popover: 0 4px 12px rgb(0 0 0 / 8%);
  --shadow-dialog: 0 12px 32px rgb(0 0 0 / 12%);
}
```

### Dark

```css
[data-theme="dark"] {
  color-scheme: dark;

  /* Neutral surfaces */
  --color-bg: #0F1114;
  --color-surface: #161A1F;
  --color-surface-subtle: #1C2026;
  --color-surface-raised: #20242A;
  --color-surface-hover: #24282E;
  --color-surface-selected: #2C3036;
  --color-surface-disabled: #202328;
  --color-sidebar: #111316;
  --color-header: #161A1F;
  --color-overlay: rgb(0 0 0 / 65%);

  /* Text and borders */
  --color-text-primary: #F5F4F1;
  --color-text-secondary: #C9CDD3;
  --color-text-muted: #9AA1A9;
  --color-text-disabled: #676E77;
  --color-text-inverse: #111111;
  --color-border: #2A2F36;
  --color-border-strong: #424850;
  --color-border-control: #737C87;
  --color-divider: #232831;

  /* Brand and tenant accent */
  --color-brand: #F5F4F1;
  --color-tenant-accent: #E7EAEE;
  --color-tenant-accent-hover: #F5F6F8;
  --color-tenant-accent-active: #FFFFFF;
  --color-tenant-on-accent: #111111;
  --color-accent: var(--color-tenant-accent);
  --color-accent-hover: var(--color-tenant-accent-hover);
  --color-accent-active: var(--color-tenant-accent-active);
  --color-on-accent: var(--color-tenant-on-accent);
  --color-focus: var(--color-tenant-accent);

  /* Occupancy - neutral */
  --color-occupancy-vacant: #A3A8AE;
  --color-occupancy-vacant-bg: #161A1F;
  --color-occupancy-occupied: #D0D3D7;
  --color-occupancy-occupied-bg: #24272C;
  --color-occupancy-due-in: #B0B5BC;
  --color-occupancy-due-in-bg: #24272C;
  --color-occupancy-due-out: #B0B5BC;
  --color-occupancy-due-out-bg: #24272C;

  /* Cleanliness */
  --color-clean-dirty: #E0AE72;
  --color-clean-dirty-indicator: #D39B58;
  --color-clean-dirty-bg: #33271B;
  --color-clean-cleaning: #82B6F5;
  --color-clean-cleaning-indicator: #5C9AE6;
  --color-clean-cleaning-bg: #1C2C42;
  --color-clean-clean: #94D3A2;
  --color-clean-clean-indicator: #83C591;
  --color-clean-clean-bg: #1E3025;
  --color-clean-inspected: #6AB583;
  --color-clean-inspected-indicator: #4B9D69;
  --color-clean-inspected-bg: #172B20;

  /* Operational serviceability */
  --color-ops-in-service: #B0B5BC;
  --color-ops-in-service-bg: #24272C;
  --color-ops-ooo: #FF9191;
  --color-ops-ooo-indicator: #E45A5A;
  --color-ops-ooo-bg: #391F22;
  --color-ops-ooo-border: #74383D;
  --color-ops-oos: #A7B0BD;
  --color-ops-oos-indicator: #8B95A3;
  --color-ops-oos-bg: #282E36;
  --color-ops-oos-border: #48515E;

  /* Privacy */
  --color-privacy-none: #9AA1A9;
  --color-privacy-none-bg: #24272C;
  --color-privacy-dnd: #C5AAF5;
  --color-privacy-dnd-indicator: #A987E8;
  --color-privacy-dnd-bg: #30253F;
  --color-privacy-mur: #70D6DC;
  --color-privacy-mur-indicator: #49C7CB;
  --color-privacy-mur-bg: #163437;

  /* Feedback */
  --color-danger: #FF9191;
  --color-danger-hover: #FFAAAA;
  --color-danger-bg: #391F22;
  --color-danger-border: #74383D;
  --color-on-danger: #211111;
  --color-warning: #EAC080;
  --color-warning-bg: #35291A;
  --color-warning-border: #665035;
  --color-success: #94D3A2;
  --color-success-bg: #1E3025;
  --color-success-border: #385942;
  --color-info: #82B6F5;
  --color-info-bg: #1C2C42;
  --color-info-border: #38577C;
  --color-overdue: var(--color-danger);
  --color-overdue-bg: var(--color-danger-bg);
  --color-sla-breach: var(--color-danger);
  --color-sla-breach-bg: var(--color-danger-bg);

  /* Connection */
  --color-live: #94D3A2;
  --color-reconnecting: #EAC080;
  --color-offline: #FF9191;

  /* Skeleton */
  --color-skeleton: #292D33;
  --color-skeleton-highlight: #353A42;

  --shadow-none: none;
  --shadow-sm: 0 1px 2px rgb(0 0 0 / 12%);
  --shadow-popover: 0 4px 12px rgb(0 0 0 / 24%);
  --shadow-dialog: 0 12px 32px rgb(0 0 0 / 40%);
}
```

## 2. Tailwind v4 — `src/styles/tailwind-theme.css`

Use `@theme inline` with a separate `hos-` namespace to avoid self-referencing variables and preserve runtime theme switching.

```css
@theme inline {
  --font-sans: var(--font-ui);
  --font-mono: var(--font-data);
  --font-hos-brand: var(--font-brand);
  --text-hos-xs: var(--text-xs);
  --text-hos-xs--line-height: var(--leading-xs);
  --text-hos-sm: var(--text-sm);
  --text-hos-sm--line-height: var(--leading-sm);
  --text-hos-base: var(--text-base);
  --text-hos-base--line-height: var(--leading-base);
  --text-hos-md: var(--text-md);
  --text-hos-md--line-height: var(--leading-md);
  --text-hos-lg: var(--text-lg);
  --text-hos-lg--line-height: var(--leading-lg);
  --text-hos-xl: var(--text-xl);
  --text-hos-xl--line-height: var(--leading-xl);
  --text-hos-2xl: var(--text-2xl);
  --text-hos-2xl--line-height: var(--leading-2xl);

  /* Neutral surfaces */
  --color-hos-bg: var(--color-bg);
  --color-hos-surface: var(--color-surface);
  --color-hos-surface-subtle: var(--color-surface-subtle);
  --color-hos-surface-raised: var(--color-surface-raised);
  --color-hos-surface-hover: var(--color-surface-hover);
  --color-hos-surface-selected: var(--color-surface-selected);
  --color-hos-surface-disabled: var(--color-surface-disabled);
  --color-hos-sidebar: var(--color-sidebar);
  --color-hos-header: var(--color-header);
  --color-hos-overlay: var(--color-overlay);

  /* Text and borders */
  --color-hos-text-primary: var(--color-text-primary);
  --color-hos-text-secondary: var(--color-text-secondary);
  --color-hos-text-muted: var(--color-text-muted);
  --color-hos-text-disabled: var(--color-text-disabled);
  --color-hos-text-inverse: var(--color-text-inverse);
  --color-hos-border: var(--color-border);
  --color-hos-border-strong: var(--color-border-strong);
  --color-hos-border-control: var(--color-border-control);
  --color-hos-divider: var(--color-divider);

  /* Brand and tenant accent */
  --color-hos-brand: var(--color-brand);
  --color-hos-tenant-accent: var(--color-tenant-accent);
  --color-hos-tenant-accent-hover: var(--color-tenant-accent-hover);
  --color-hos-tenant-accent-active: var(--color-tenant-accent-active);
  --color-hos-tenant-on-accent: var(--color-tenant-on-accent);
  --color-hos-accent: var(--color-accent);
  --color-hos-accent-hover: var(--color-accent-hover);
  --color-hos-accent-active: var(--color-accent-active);
  --color-hos-on-accent: var(--color-on-accent);
  --color-hos-focus: var(--color-focus);

  /* Occupancy - neutral */
  --color-hos-occupancy-vacant: var(--color-occupancy-vacant);
  --color-hos-occupancy-vacant-bg: var(--color-occupancy-vacant-bg);
  --color-hos-occupancy-occupied: var(--color-occupancy-occupied);
  --color-hos-occupancy-occupied-bg: var(--color-occupancy-occupied-bg);
  --color-hos-occupancy-due-in: var(--color-occupancy-due-in);
  --color-hos-occupancy-due-in-bg: var(--color-occupancy-due-in-bg);
  --color-hos-occupancy-due-out: var(--color-occupancy-due-out);
  --color-hos-occupancy-due-out-bg: var(--color-occupancy-due-out-bg);

  /* Cleanliness */
  --color-hos-clean-dirty: var(--color-clean-dirty);
  --color-hos-clean-dirty-indicator: var(--color-clean-dirty-indicator);
  --color-hos-clean-dirty-bg: var(--color-clean-dirty-bg);
  --color-hos-clean-cleaning: var(--color-clean-cleaning);
  --color-hos-clean-cleaning-indicator: var(--color-clean-cleaning-indicator);
  --color-hos-clean-cleaning-bg: var(--color-clean-cleaning-bg);
  --color-hos-clean-clean: var(--color-clean-clean);
  --color-hos-clean-clean-indicator: var(--color-clean-clean-indicator);
  --color-hos-clean-clean-bg: var(--color-clean-clean-bg);
  --color-hos-clean-inspected: var(--color-clean-inspected);
  --color-hos-clean-inspected-indicator: var(--color-clean-inspected-indicator);
  --color-hos-clean-inspected-bg: var(--color-clean-inspected-bg);

  /* Operational serviceability */
  --color-hos-ops-in-service: var(--color-ops-in-service);
  --color-hos-ops-in-service-bg: var(--color-ops-in-service-bg);
  --color-hos-ops-ooo: var(--color-ops-ooo);
  --color-hos-ops-ooo-indicator: var(--color-ops-ooo-indicator);
  --color-hos-ops-ooo-bg: var(--color-ops-ooo-bg);
  --color-hos-ops-ooo-border: var(--color-ops-ooo-border);
  --color-hos-ops-oos: var(--color-ops-oos);
  --color-hos-ops-oos-indicator: var(--color-ops-oos-indicator);
  --color-hos-ops-oos-bg: var(--color-ops-oos-bg);
  --color-hos-ops-oos-border: var(--color-ops-oos-border);

  /* Privacy */
  --color-hos-privacy-none: var(--color-privacy-none);
  --color-hos-privacy-none-bg: var(--color-privacy-none-bg);
  --color-hos-privacy-dnd: var(--color-privacy-dnd);
  --color-hos-privacy-dnd-indicator: var(--color-privacy-dnd-indicator);
  --color-hos-privacy-dnd-bg: var(--color-privacy-dnd-bg);
  --color-hos-privacy-mur: var(--color-privacy-mur);
  --color-hos-privacy-mur-indicator: var(--color-privacy-mur-indicator);
  --color-hos-privacy-mur-bg: var(--color-privacy-mur-bg);

  /* Feedback */
  --color-hos-danger: var(--color-danger);
  --color-hos-danger-hover: var(--color-danger-hover);
  --color-hos-danger-bg: var(--color-danger-bg);
  --color-hos-danger-border: var(--color-danger-border);
  --color-hos-on-danger: var(--color-on-danger);
  --color-hos-warning: var(--color-warning);
  --color-hos-warning-bg: var(--color-warning-bg);
  --color-hos-warning-border: var(--color-warning-border);
  --color-hos-success: var(--color-success);
  --color-hos-success-bg: var(--color-success-bg);
  --color-hos-success-border: var(--color-success-border);
  --color-hos-info: var(--color-info);
  --color-hos-info-bg: var(--color-info-bg);
  --color-hos-info-border: var(--color-info-border);
  --color-hos-overdue: var(--color-overdue);
  --color-hos-overdue-bg: var(--color-overdue-bg);
  --color-hos-sla-breach: var(--color-sla-breach);
  --color-hos-sla-breach-bg: var(--color-sla-breach-bg);

  /* Connection */
  --color-hos-live: var(--color-live);
  --color-hos-reconnecting: var(--color-reconnecting);
  --color-hos-offline: var(--color-offline);

  /* Skeleton */
  --color-hos-skeleton: var(--color-skeleton);
  --color-hos-skeleton-highlight: var(--color-skeleton-highlight);

  --spacing: 4px;
  --spacing-hos-sidebar: var(--sidebar-width);
  --spacing-hos-sidebar-collapsed: var(--sidebar-collapsed-width);
  --spacing-hos-header: var(--header-height);
  --spacing-hos-mobile-nav: var(--mobile-nav-height);
  --spacing-hos-control-sm: var(--control-height-sm);
  --spacing-hos-control-md: var(--control-height-md);
  --spacing-hos-control-lg: var(--control-height-lg);
  --spacing-hos-touch: var(--touch-target-min);
  --spacing-hos-table-row: var(--table-row-height);
  --spacing-hos-room-width: var(--room-card-min-width);
  --spacing-hos-room-height: var(--room-card-min-height);
  --spacing-hos-room-gap: var(--room-card-gap);
  --spacing-hos-room-stripe: var(--room-state-stripe);
  --radius-hos-sm: var(--radius-sm);
  --radius-hos-md: var(--radius-md);
  --radius-hos-lg: var(--radius-lg);
  --radius-hos-pill: var(--radius-pill);
  --shadow-hos-sm: var(--shadow-sm);
  --shadow-hos-popover: var(--shadow-popover);
  --shadow-hos-dialog: var(--shadow-dialog);
  --ease-hos-standard: var(--ease-standard);
}

@custom-variant dark (&:where([data-theme="dark"], [data-theme="dark"] *));
```

## 3. Material Symbols Outlined

### Room states and feedback

| Category | State | Icon name |
|---|---|---|
| Occupancy | Vacant | `bed` |
| Occupancy | Occupied | `person` |
| Occupancy | Due in | `login` |
| Occupancy | Due out | `logout` |
| Cleanliness | Dirty | `cleaning_services` |
| Cleanliness | Cleaning | `autorenew` |
| Cleanliness | Clean | `check` |
| Cleanliness | Inspected | `verified` |
| Operational | In service | `check_circle` |
| Operational | OOO | `block` |
| Operational | OOS | `build` |
| Privacy | None | `remove` |
| Privacy | DND | `do_not_disturb_on` |
| Privacy | MUR | `room_service` |
| Alert | Warning | `warning` |
| Alert | Error | `error` |
| Alert | Overdue | `schedule` |
| Alert | SLA breach | `notification_important` |
| Connection | Live | `sensors` |
| Connection | Reconnecting | `sync` |
| Connection | Offline | `cloud_off` |

### Navigation

| Category | State | Icon name |
|---|---|---|
| Operations | Command Center | `space_dashboard` |
| Operations | Front Desk | `concierge` |
| Operations | Reservations | `mobile_ticket` |
| Operations | Room Board | `meeting_room` |
| Operations | Housekeeping | `cleaning_services` |
| Operations | Maintenance | `handyman` |
| Operations | Ops Timeline | `timeline` |
| Settings | Property | `apartment` |
| Settings | Rooms & Rates | `key` |
| Settings | Staff & Roles | `badge` |
| Mobile | Home | `home` |
| Mobile | My Tasks | `assignment` |
| Mobile | Room Board | `meeting_room` |
| Mobile | More | `more_horiz` |
| Guest | Room Service | `room_service` |
| Guest | Housekeeping Request | `cleaning_services` |
| Guest | My Bill | `receipt_long` |
| Guest | Hotel Info | `info` |
| Guest | Contact Reception | `concierge` |
| Guest | Language | `language` |

### Actions

| Category | State | Icon name |
|---|---|---|
| Action | New Reservation | `add` |
| Action | Check-in | `login` |
| Action | Check-out | `logout` |
| Action | Assign Room | `key` |
| Action | Room Move | `swap_horiz` |
| Action | Record Payment | `payments` |
| Action | Reverse Transaction | `undo` |
| Action | Night Audit | `fact_check` |
| Action | QR Code | `qr_code_2` |
| Action | Filter | `tune` |
| Action | Search | `search` |
| Action | Notifications | `notifications` |
| Action | Light Mode | `light_mode` |
| Action | Dark Mode | `dark_mode` |
| Action | Expand | `open_in_full` |
| Action | Close | `close` |
| Action | Retry | `refresh` |
| Action | More Options | `more_vert` |
| Action | Collapse Sidebar | `left_panel_close` |
| Action | Expand Sidebar | `left_panel_open` |
| Action | Edit | `edit` |
| Action | Delete | `delete` |

Dirty = broom; Cleaning = circular arrows; Clean = checkmark; Inspected = verification seal. Do not use color alone. Do not animate `autorenew` continuously by default.

### Angular Material example

```html
<span class="status-inline text-hos-clean-inspected">
  <mat-icon fontSet="material-symbols-outlined"
    aria-hidden="true" class="status-icon">verified</mat-icon>
  <span>Inspected</span>
</span>
```

### Icon styles

```css
.material-symbols-outlined {
  font-family: "Material Symbols Outlined";
  font-weight: normal;
  font-style: normal;
  font-size: 20px;
  line-height: 1;
  display: inline-block;
  flex-shrink: 0;
  letter-spacing: normal;
  text-transform: none;
  white-space: nowrap;
  word-wrap: normal;
  direction: ltr;
  font-feature-settings: "liga";
  -webkit-font-smoothing: antialiased;
  font-variation-settings: "FILL" 0, "wght" 400, "GRAD" 0, "opsz" 20;
}
.mat-icon.material-symbols-outlined {
  width: 20px;
  height: 20px;
}
.status-icon.material-symbols-outlined {
  font-size: 16px;
  width: 16px;
  height: 16px;
  font-variation-settings: "FILL" 0, "wght" 500, "GRAD" 0, "opsz" 20;
}
.critical-icon.material-symbols-outlined {
  font-variation-settings: "FILL" 1, "wght" 500, "GRAD" 0, "opsz" 20;
}
```

## 4. Fonts

| Font | Weight | Usage |
|---|---:|---|
| Cormorant Garamond | 600 | Brand wordmark only |
| IBM Plex Sans | 400 | Body and descriptions |
| IBM Plex Sans | 500 | Buttons, navigation, labels |
| IBM Plex Sans | 600 | Page and section headings |
| IBM Plex Sans | 700 | Strong emphasis |
| IBM Plex Mono | 400 | Dates, times, prices |
| IBM Plex Mono | 500 | Room numbers, table data |
| IBM Plex Mono | 600 | KPIs and financial totals |

### Install

```bash
npm install @fontsource/cormorant-garamond @fontsource/ibm-plex-sans @fontsource/ibm-plex-mono
```

### `src/styles/fonts.css`

```css
@import "@fontsource/cormorant-garamond/600.css";
@import "@fontsource/ibm-plex-sans/400.css";
@import "@fontsource/ibm-plex-sans/500.css";
@import "@fontsource/ibm-plex-sans/600.css";
@import "@fontsource/ibm-plex-sans/700.css";
@import "@fontsource/ibm-plex-mono/400.css";
@import "@fontsource/ibm-plex-mono/500.css";
@import "@fontsource/ibm-plex-mono/600.css";
```

### `src/index.html` — inside `<head>`

```html
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Material+Symbols+Outlined:opsz,wght,FILL,GRAD@20..48,400..500,0..1,0&display=block" />
```

### Typography scale

| Component | Font | Size / line height | Weight |
|---|---|---|---:|
| Brand wordmark | Cormorant Garamond | 28 / 32 px | 600 |
| KPI value | IBM Plex Mono | 32 / 40 px | 600 |
| Page title | IBM Plex Sans | 24 / 32 px | 600 |
| Section heading | IBM Plex Sans | 20 / 28 px | 600 |
| Subheading | IBM Plex Sans | 16 / 24 px | 600 |
| Navigation | IBM Plex Sans | 14 / 20 px | 500 |
| Body | IBM Plex Sans | 14 / 20 px | 400 |
| Button | IBM Plex Sans | 14 / 20 px | 500 |
| Table text | IBM Plex Sans | 13 / 18 px | 400 |
| Table numeric data | IBM Plex Mono | 13 / 18 px | 400 |
| Room number | IBM Plex Mono | 14 / 20 px | 500 |
| Status label | IBM Plex Sans | 12 / 16 px | 500 |
| Timestamp | IBM Plex Mono | 12 / 16 px | 400 |
| Metadata | IBM Plex Sans | 12 / 16 px | 400 |

## 5. Global styles — `src/styles.css`

**Root font size stays at the browser default (16px); body text is 14px (`--text-base`).** Implementation decision
(task 0.12b, owner 2026-12-14): `html { font-size: 14px }` would shrink every rem-based size — Angular Material's
typography, density and component sizes, and Tailwind's rem utilities — and would override the user's browser
font-size preference (WCAG 1.4.4). Token sizes are in px, so the scale below is unchanged; only the `html` rule is
replaced by `body { font-size: var(--text-base) }`.

```css
@import "tailwindcss";
@import "./styles/fonts.css";
@import "./styles/design-tokens.css";
@import "./styles/tailwind-theme.css";

@layer base {
  html {
    font-family: var(--font-ui);
    background: var(--color-bg);
    color: var(--color-text-primary);
  }
  body {
    margin: 0;
    min-height: 100vh;
    font-size: var(--text-base);
    line-height: var(--leading-base);
  }
  button, input, textarea, select { font: inherit; }
  :focus-visible {
    outline: 2px solid var(--color-focus);
    outline-offset: 2px;
  }
  ::selection {
    background: var(--color-surface-selected);
    color: var(--color-text-primary);
  }
}

@layer components {
  .brand-wordmark {
    font-family: var(--font-brand);
    font-weight: 600;
    letter-spacing: -0.025em;
    color: var(--color-brand);
  }
  .data-text {
    font-family: var(--font-data);
    font-variant-numeric: tabular-nums lining-nums;
  }
  .status-inline {
    display: inline-flex;
    align-items: center;
    gap: var(--space-1);
    font-size: var(--text-xs);
    font-weight: 500;
    white-space: nowrap;
  }
  .room-cell {
    min-width: var(--room-card-min-width);
    min-height: var(--room-card-min-height);
    border: 1px solid var(--color-border);
    border-inline-start: var(--room-state-stripe) solid
      var(--room-cleanliness-color, var(--color-border));
    border-radius: var(--radius-sm);
    background: var(--color-surface);
  }
  .room-cell:hover {
    border-color: var(--color-border-strong);
    border-inline-start-color: var(--room-cleanliness-color, var(--color-border));
  }
  .room-cell[data-selected="true"] {
    outline: 2px solid var(--color-focus);
    outline-offset: 1px;
  }
  .room-cell[data-occupancy="occupied"] {
    background: var(--color-occupancy-occupied-bg);
  }
  .room-cell[data-occupancy="vacant"] {
    background: var(--color-occupancy-vacant-bg);
  }
  .room-cell[data-cleanliness="dirty"] {
    --room-cleanliness-color: var(--color-clean-dirty-indicator);
  }
  .room-cell[data-cleanliness="cleaning"] {
    --room-cleanliness-color: var(--color-clean-cleaning-indicator);
  }
  .room-cell[data-cleanliness="clean"] {
    --room-cleanliness-color: var(--color-border);
  }
  .room-cell[data-cleanliness="inspected"] {
    --room-cleanliness-color: var(--color-border-strong);
  }
  .critical-status {
    background: var(--color-danger-bg);
    border: 1px solid var(--color-danger-border);
    color: var(--color-danger);
    border-radius: var(--radius-sm);
  }
}

@media (pointer: coarse) {
  button, [role="button"], input, select {
    min-height: var(--touch-target-min);
  }
  .icon-button {
    min-width: var(--touch-target-min);
    min-height: var(--touch-target-min);
  }
}
@media (prefers-reduced-motion: reduce) {
  :root {
    --duration-fast: 0ms;
    --duration-normal: 0ms;
    --duration-slow: 0ms;
  }
}
```

Set the theme on the document root:

```typescript
document.documentElement.dataset.theme = 'dark';
// Or: document.documentElement.dataset.theme = 'light';
```

## 6. Non-negotiable design rules

### Visual identity

- Warm neutral surfaces, neutral sidebar and header in both themes.
- Color communicates operational meaning. No decorative gradients, glassmorphism, oversized radius or shadows.
- No photography in staff interfaces. Photography is allowed only in guest app and landing page.
- Cormorant Garamond is reserved for the brand; IBM Plex Sans for UI; IBM Plex Mono for room numbers, dates, timestamps, monetary amounts and KPI values.
- Minimum text size 12px; minimum mobile touch target 44 x 44px.

### Room state model

- Occupancy, cleanliness, operational state and privacy are independent dimensions.
- Occupancy uses neutral surfaces and explicit labels; Due in and Due out are additional occupancy flags.
- Cleanliness uses a thin leading stripe, a distinct icon and short text label on every room, including OOO/OOS rooms.
- Operational and privacy states use separate indicators. OOO must never replace the cleanliness stripe.
- OOO: Out of order — inventory blocked. OOS: Out of service (still sellable).
- DND is a guest preference, not an error. MUR is cyan, not Cleaning blue.
- Dirty: broom; Cleaning: circular arrows; Clean: checkmark; Inspected: verification seal.
- Normal occupancy, in-service and no-privacy-request states remain neutral gray.
- Quiet normal states (owner, 2026-12-14): a squint at the rack shows only the rooms that need someone. Colored stripe and icon only for Dirty, Cleaning, OOO, OOS, DND and MUR. Clean: neutral stripe (`--color-border`), muted icon and label. Inspected: one light accent only — a slightly stronger neutral stripe (`--color-border-strong`), secondary icon and label (no green: a squint at the rack must not find it). A filled background only for OOO; Dirty is stripe + icon + label.
- Room cells all have the same height (72 px) and four fixed lines: number (corner: conflict, VIP), occupancy (end: DND/MUR icon), cleanliness, operational (corner: due in, due out). Short labels never truncate: Occ, Vac, Dirty, Clng., Clean, Insp. (TR: Dolu, Boş, Kirli, Tmzl., Temiz, Kont.); the full state is the cell's accessible name and tooltip, and the legend explains every corner icon.
- A dirty room with an arrival today shows the guest's ETA in Requires attention ("208 — due 15:20, still dirty"); once the ETA has passed it is marked Overdue (`schedule` icon, danger tone) and moves to the top of its group.
- Never communicate a state by color alone. Reserve solid colored badges for critical states. Background tokens are optional, not mandatory chips.
- No decorative colored KPI icon containers.

### Command Center

- Show all 42 rooms, grouped by floor, in a compact room rack.
- Preserve all four independent room-state dimensions.
- Short, actionable Requires Attention entries.
- Separate OOO and OOS. 42 total, 2 OOO, 40 sellable; 30 occupied / 40 sellable = 75.0%; 12 vacant total.
- Expected arrivals 8; expected departures 6.
- Housekeeping: Dirty 6, Cleaning 4, Clean 20, Inspected 12; total 42.
- Business date: 12 Dec 2026, 14:52, Europe/Istanbul. Timeline contains only realized events at or before 14:52. Upcoming arrivals belong in attention or arrivals lists.
- Light and dark themes must use identical layouts, data, icons and information hierarchy.
- The light mockup (05) is the layout reference and the dark mockup (06) is a colour reference only; the bottom-left card shows the selected room's details ("Room 204 — Occupied"), not a "Special Rooms" list.
- 108 and 312 are OOO. 213 is OOS. Room 108 conflicts with Lucas Price on 13 Dec. Room 204: Daniel Moore, occupied + dirty + DND; room 207: Emma Wallace, occupied + MUR; room 208: vacant + dirty, Amelia Foster due at 15:20; room 308: checked out at 14:10 and inspected at 14:48.

### Tenant customization

- Neutral ink accent in light mode and off-white in dark mode by default.
- Tenant accent must not override or derive semantic status colors. Validate tenant foreground/background contrast.

### Implementation and verification

- Angular Material 3 + Tailwind CSS v4. Use semantic design tokens, no hardcoded hex in components.
- Material Symbols Outlined consistently; custom hotel-specific icons only when necessary.
- Respect reduced motion and WCAG AA accessibility requirements.
- These are implementation specifications, not a tested application. Verify Angular Material theme integration, actual font/icon rendering, WCAG contrast, color-vision simulations and room rack responsive layout before release. In particular, the full 42-room rack may need a different floor grouping or horizontal scroll at narrower widths; do not shrink text below 12px.
