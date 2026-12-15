import {
  DemoSandbox,
  demoPanelName,
  readDemoPanel,
  readDemoSandbox,
  resolveDemoPanel,
  writeDemoSandbox,
} from './demo-sandbox';

const sandbox = (expiresAt: string): DemoSandbox => ({
  id: 's-1',
  token: 'secret',
  expiresAt,
  hotel: { tenantId: 't-1', name: 'Aurora Hotels', accentLight: '#8A4B2A', accentDark: '#E0A97E' },
  sibling: { tenantId: 't-2', name: 'Harbor City Hotel', accentLight: '#24577F', accentDark: '#8EC1E8' },
});

describe('demo panels', () => {
  it('round-trips a panel through its frame name', () => {
    expect(readDemoPanel(demoPanelName({ role: 'Housekeeper', hotel: 'Hotel' }))).toEqual({
      role: 'Housekeeper',
      hotel: 'Hotel',
    });
    expect(readDemoPanel(demoPanelName({ role: 'Receptionist', hotel: 'Sibling' }))).toEqual({
      role: 'Receptionist',
      hotel: 'Sibling',
    });
  });

  it('is no panel for a normal window or a forged name', () => {
    expect(readDemoPanel('')).toBeNull();
    expect(readDemoPanel(undefined)).toBeNull();
    expect(readDemoPanel('hos-demo-panel:Owner:Hotel')).toBeNull();
    expect(readDemoPanel('hos-demo-panel:Receptionist:Elsewhere')).toBeNull();
  });
});

describe('stored demo sandbox', () => {
  beforeEach(() => localStorage.clear());

  it('is kept until it expires', () => {
    writeDemoSandbox(localStorage, sandbox(new Date(Date.now() + 60_000).toISOString()));
    expect(readDemoSandbox(localStorage)?.id).toBe('s-1');

    writeDemoSandbox(localStorage, sandbox(new Date(Date.now() - 1).toISOString()));
    expect(readDemoSandbox(localStorage)).toBeNull();
  });

  it('survives broken storage content', () => {
    localStorage.setItem('hos.demo.sandbox', '{not json');
    expect(readDemoSandbox(localStorage)).toBeNull();
  });
});

describe('resolveDemoPanel', () => {
  const frame = (name: string, search: string) => ({ name, top: {}, location: { search } }) as unknown as Window;

  it('takes the panel from the first URL and keeps it in the window name', () => {
    const window = frame('', '?demoPanel=Manager:Hotel');
    expect(resolveDemoPanel(window)).toEqual({ role: 'Manager', hotel: 'Hotel' });
    expect(window.name).toBe('hos-demo-panel:Manager:Hotel');
  });

  it('is never a panel in a top-level window', () => {
    const top = { name: '', location: { search: '?demoPanel=Manager:Hotel' } } as unknown as Window & { top: Window };
    (top as { top: Window }).top = top;
    expect(resolveDemoPanel(top)).toBeNull();
  });
});
