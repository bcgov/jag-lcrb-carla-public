import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ALERT } from './alert';
import { ALERT_DIALOG } from './alert-dialog';
import { Badge } from './badge';
import { Button } from './button';
import { CARD } from './card';
import { TABLE } from './table';
import { TABS } from './tabs';
import { Tooltip } from './tooltip';

const tick = (ms = 0) => new Promise((resolve) => setTimeout(resolve, ms));

async function render<T>(host: new () => T) {
  const fixture = TestBed.createComponent(host);
  document.body.appendChild(fixture.nativeElement);
  const settle = async (ms = 0) => {
    fixture.detectChanges();
    await fixture.whenStable();
    await tick(ms);
    fixture.detectChanges();
  };
  await settle();
  const get = (selector: string) => document.querySelector(selector) as HTMLElement;
  return { host: fixture.componentInstance, get, settle };
}

afterEach(() => {
  document.querySelectorAll('.cdk-overlay-container').forEach((c) => (c.innerHTML = ''));
});

describe('button', () => {
  @Component({
    imports: [Button],
    template: `<button uiButton id="default">A</button>
      <button uiButton id="large" size="lg">B</button>
      <a uiButton id="link" href="/x" variant="outline" class="px-2">C</a>`,
  })
  class Host {}

  it('uses the medium and large heights, and a consumer class wins', async () => {
    const { get } = await render(Host);
    expect(get('#default').className).toContain('min-h-10');
    expect(get('#large').className).toContain('min-h-12');
    expect(get('#link').className).toContain('px-2');
    expect(get('#link').className).not.toContain('px-4');
  });
});

describe('alert', () => {
  @Component({
    imports: [...ALERT],
    template: `<div uiAlert id="info"><div uiAlertTitle>Note</div></div>
      <div uiAlert id="error" variant="destructive"><div uiAlertDescription>Failed</div></div>`,
  })
  class Host {}

  it('only an error interrupts the screen reader', async () => {
    const { get } = await render(Host);
    expect(get('#info').getAttribute('role')).toBe('status');
    expect(get('#error').getAttribute('role')).toBe('alert');
  });
});

describe('card and badge', () => {
  @Component({
    imports: [...CARD, Badge],
    template: `<div uiCard id="card">
      <div uiCardContent class="px-4"><span uiBadge id="badge" variant="secondary">New</span></div>
    </div>`,
  })
  class Host {}

  it('render their slots and styles', async () => {
    const { get } = await render(Host);
    expect(get('#card').getAttribute('data-slot')).toBe('card');
    expect(get('#card [data-slot="card-content"]').className).toBe('px-4');
    expect(get('#badge').className).toContain('bg-secondary');
  });
});

describe('table', () => {
  @Component({
    imports: [...TABLE],
    template: `<ui-table class="min-w-full">
      <caption uiTableCaption>
        Licences
      </caption>
      <thead uiTableHeader>
        <tr uiTableRow>
          <th uiTableHead scope="col">Number</th>
        </tr>
      </thead>
      <tbody uiTableBody>
        <tr uiTableRow>
          <td uiTableCell>1</td>
        </tr>
      </tbody>
    </ui-table>`,
  })
  class Host {}

  it('is a native table in a container that the keyboard can scroll', async () => {
    const { get } = await render(Host);
    const table = get('table');
    expect(table.querySelector('caption')!.textContent).toContain('Licences');
    expect(table.className).toContain('min-w-full');
    expect(table.parentElement!.getAttribute('tabindex')).toBe('0');
  });
});

describe('tabs', () => {
  @Component({
    imports: [...TABS],
    template: `<div uiTabs [(value)]="tab">
      <div uiTabsList aria-label="Sections">
        <button uiTabsTrigger class="ta" value="a">A</button>
        <button uiTabsTrigger class="tb" value="b">B</button>
      </div>
      <div uiTabsContent value="a">Panel A</div>
      <div uiTabsContent value="b">Panel B</div>
    </div>`,
  })
  class Host {
    tab = signal<string | undefined>('a');
  }

  it('connects each tab to its panel, and the arrow keys change the tab', async () => {
    const { get, host, settle } = await render(Host);
    const panel = (tab: string) =>
      document.getElementById(get(tab).getAttribute('aria-controls')!)!;
    expect(get('.ta').getAttribute('aria-selected')).toBe('true');
    expect(panel('.ta').textContent).toContain('Panel A');
    expect(panel('.ta').getAttribute('role')).toBe('tabpanel');
    expect(panel('.ta').getAttribute('aria-labelledby')).toBe(get('.ta').id);
    expect(panel('.tb').hidden).toBe(true);
    get('.ta').focus();
    get('.ta').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    await settle();
    expect(host.tab()).toBe('b');
    expect(document.activeElement).toBe(get('.tb'));
    expect(panel('.tb').textContent).toContain('Panel B');
    expect(panel('.ta').hidden).toBe(true);
  });
});

describe('tabs without a selected tab', () => {
  @Component({
    imports: [...TABS],
    template: `<div uiTabs [value]="tab()">
      <div uiTabsList aria-label="Sections">
        <button uiTabsTrigger value="a" disabled>A</button>
        <button uiTabsTrigger value="b">B</button>
        <button uiTabsTrigger value="c">C</button>
      </div>
    </div>`,
  })
  class Host {
    tab = signal<string | undefined>(undefined);
  }

  it.each([undefined, 'a', 'x'])(
    'the first enabled tab takes the focus (value %s)',
    async (tab) => {
      const { host, settle } = await render(Host);
      host.tab.set(tab);
      await settle();
      const stops = [...document.querySelectorAll<HTMLElement>('[role="tab"]')].filter(
        (t) => t.tabIndex === 0,
      );
      expect(stops.map((t) => t.textContent)).toEqual(['B']);
    },
  );
});

describe('alert dialog', () => {
  @Component({
    imports: [...ALERT_DIALOG],
    template: `<ui-alert-dialog
      [state]="open() ? 'open' : 'closed'"
      (stateChanged)="open.set($event === 'open')"
    >
      <ui-alert-dialog-content *uiAlertDialogPortal>
        <h2 uiAlertDialogTitle>Cancel the application?</h2>
        <button uiAlertDialogCancel id="keep">Keep</button>
      </ui-alert-dialog-content>
    </ui-alert-dialog>`,
  })
  class Host {
    open = signal(false);
  }

  it('is one named alertdialog, and Cancel closes it', async () => {
    const { get, host, settle } = await render(Host);
    host.open.set(true);
    await settle();
    const dialogs = document.querySelectorAll('[role="alertdialog"], [role="dialog"]');
    expect(dialogs.length).toBe(1);
    const title = document.getElementById(dialogs[0].getAttribute('aria-labelledby')!);
    expect(title!.textContent).toBe('Cancel the application?');
    get('#keep').click();
    await settle();
    expect(host.open()).toBe(false);
  });
});

describe('tooltip', () => {
  @Component({
    imports: [Tooltip],
    template: `<button id="help" aria-describedby="fee-note" [uiTooltip]="tip" delayDuration="0">
        Help
      </button>
      <ng-template #tip>More details</ng-template>`,
  })
  class Host {}
  const tip = () => document.querySelector<HTMLElement>('[role="tooltip"]');
  /** The test environment does not report `:focus-visible`; the browser tests check the real one. */
  const focusWithKeyboard = (el: HTMLElement) => {
    vi.spyOn(el, 'matches').mockReturnValue(true);
    el.focus();
  };

  it('opens on focus, describes its trigger, and Escape closes it', async () => {
    const { get, settle } = await render(Host);
    focusWithKeyboard(get('#help'));
    await settle();
    expect(tip()!.textContent).toContain('More details');
    expect(get('#help').getAttribute('aria-describedby')).toBe(`fee-note ${tip()!.id}`);
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await settle();
    expect(tip()).toBeNull();
    expect(document.querySelectorAll('ui-tooltip-content').length).toBe(0);
    expect(get('#help').getAttribute('aria-describedby')).toBe('fee-note');
  });

  it('stays open while the trigger has the focus or the pointer', async () => {
    const { get, settle } = await render(Host);
    const help = get('#help');
    focusWithKeyboard(help);
    help.dispatchEvent(new Event('pointerenter'));
    help.dispatchEvent(new Event('pointerleave'));
    await settle(200);
    expect(tip()).not.toBeNull();
    help.dispatchEvent(new Event('pointerenter'));
    help.blur();
    await settle(200);
    expect(tip()).not.toBeNull();
    help.dispatchEvent(new Event('pointerleave'));
    await settle(200);
    expect(tip()).toBeNull();
  });

  it('stays open while the pointer is on the tooltip', async () => {
    const { get, settle } = await render(Host);
    get('#help').dispatchEvent(new Event('pointerenter'));
    await settle(10);
    get('#help').dispatchEvent(new Event('pointerleave'));
    tip()!.dispatchEvent(new Event('pointerenter'));
    await settle(200);
    expect(tip()).not.toBeNull();
    tip()!.dispatchEvent(new Event('pointerleave'));
    await settle(200);
    expect(tip()).toBeNull();
  });
});
