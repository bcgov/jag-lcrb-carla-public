import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Checkbox } from './checkbox';
import { Input } from './input';
import { RADIO_GROUP } from './radio-group';
import { SELECT } from './select';
import { Switch } from './switch';
import { Textarea } from './textarea';

const tick = () => new Promise((resolve) => setTimeout(resolve, 0));

async function render<T>(host: new () => T) {
  const fixture = TestBed.createComponent(host);
  document.body.appendChild(fixture.nativeElement);
  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    await tick();
    fixture.detectChanges();
  };
  await settle();
  const get = (selector: string) => document.querySelector(selector) as HTMLElement;
  const press = async (el: HTMLElement, key: string) => {
    el.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
    await settle();
  };
  const click = async (selector: string) => {
    get(selector).click();
    await settle();
  };
  return { host: fixture.componentInstance, get, press, click, settle };
}

afterEach(() => {
  document.querySelectorAll('.cdk-overlay-container').forEach((c) => (c.innerHTML = ''));
});

describe('checkbox and switch', () => {
  @Component({
    imports: [Checkbox, Switch],
    template: `
      <button uiCheckbox id="two-way" aria-label="A" [(checked)]="checked"></button>
      <button
        uiCheckbox
        id="bound"
        aria-label="B"
        [checked]="true"
        (checkedChange)="events.push($event)"
      ></button>
      <button uiCheckbox id="disabled" aria-label="C" disabled [(checked)]="off"></button>
      <button uiSwitch id="switch" aria-label="D" [(checked)]="on"></button>
      <button uiSwitch id="own-state" aria-label="E" defaultChecked></button>
    `,
  })
  class Host {
    checked = signal(false);
    off = signal(false);
    on = signal(true);
    events: boolean[] = [];
  }

  it('are native buttons with the correct role, so Space works', async () => {
    const { get } = await render(Host);
    expect(get('#two-way').tagName).toBe('BUTTON');
    expect(get('#two-way').getAttribute('role')).toBe('checkbox');
    expect(get('#switch').getAttribute('role')).toBe('switch');
  });

  it('show the new state when the click handler returns', async () => {
    const { get, host } = await render(Host);
    get('#two-way').click();
    expect(get('#two-way').getAttribute('aria-checked')).toBe('true');
    expect(host.checked()).toBe(true);
    get('#switch').click();
    expect(get('#switch').getAttribute('aria-checked')).toBe('false');
  });

  it('a bound value wins, and a click only emits', async () => {
    const { get, click, host } = await render(Host);
    await click('#bound');
    expect(host.events).toEqual([false]);
    expect(get('#bound').getAttribute('aria-checked')).toBe('true');
  });

  it('keeps its own state without a binding', async () => {
    const { get, click } = await render(Host);
    await click('#own-state');
    expect(get('#own-state').getAttribute('aria-checked')).toBe('false');
  });

  it('a disabled checkbox does not change', async () => {
    const { click, host } = await render(Host);
    await click('#disabled');
    expect(host.off()).toBe(false);
  });
});

describe('radio group', () => {
  @Component({
    imports: [...RADIO_GROUP],
    template: `<div uiRadioGroup aria-label="Choice" [(value)]="choice">
      <button uiRadioGroupItem id="a" value="a" aria-label="A"></button>
      <button uiRadioGroupItem id="b" value="b" aria-label="B" disabled></button>
      <button uiRadioGroupItem id="c" value="c" aria-label="C"></button>
    </div>`,
  })
  class Host {
    choice = signal<string | undefined>('a');
  }

  it('has the radio roles and one tab stop', async () => {
    const { get } = await render(Host);
    expect(get('[role="radiogroup"]')).not.toBeNull();
    expect(get('#a').getAttribute('aria-checked')).toBe('true');
    expect(get('#a').getAttribute('tabindex')).toBe('0');
    expect(get('#c').getAttribute('tabindex')).toBe('-1');
  });

  it('arrow keys select, skip disabled items and go round', async () => {
    const { get, press, host } = await render(Host);
    get('#a').focus();
    await press(get('#a'), 'ArrowDown');
    expect(host.choice()).toBe('c');
    expect(document.activeElement).toBe(get('#c'));
    await press(get('#c'), 'ArrowDown');
    expect(host.choice()).toBe('a');
  });
});

describe('radio group tab stop', () => {
  @Component({
    imports: [...RADIO_GROUP],
    template: `<div uiRadioGroup aria-label="Choice" [value]="choice()">
      @for (item of items(); track item.value) {
        <button
          uiRadioGroupItem
          [attr.aria-label]="item.value"
          [value]="item.value"
          [disabled]="item.disabled"
        ></button>
      }
    </div>`,
  })
  class Host {
    choice = signal<string | undefined>(undefined);
    items = signal([
      { value: 'a', disabled: true },
      { value: 'b', disabled: false },
      { value: 'c', disabled: false },
    ]);
  }
  const tabStops = () =>
    [...document.querySelectorAll('[role="radio"][tabindex="0"]')].map((r) =>
      r.getAttribute('aria-label'),
    );

  it.each([
    ['nothing is selected', undefined, 'b'],
    ['the selected item is disabled', 'a', 'b'],
    ['the value matches no item', 'x', 'b'],
    ['an enabled item is selected', 'c', 'c'],
  ])('is one enabled item when %s', async (_case, choice, expected) => {
    const { host, settle } = await render(Host);
    host.choice.set(choice);
    await settle();
    expect(tabStops()).toEqual([expected]);
  });
});

describe('select', () => {
  @Component({
    imports: [...SELECT],
    template: `<label for="trigger">Licence</label>
      <ui-select [(value)]="value">
        <button uiSelectTrigger id="trigger">
          <span uiSelectValue placeholder="Choose a licence"></span>
        </button>
        <ng-template uiSelectContent>
          <ui-select-item value="1">Licence one</ui-select-item>
          <ui-select-item value="2">Licence two</ui-select-item>
        </ng-template>
      </ui-select>`,
  })
  class Host {
    value = signal<string | undefined>(undefined);
  }
  const options = () =>
    Array.from(document.querySelectorAll<HTMLElement>('.cdk-overlay-container [role="option"]'));

  it('opens a named list that the trigger controls', async () => {
    const { get, click } = await render(Host);
    const trigger = get('#trigger');
    expect(trigger.getAttribute('role')).toBe('combobox');
    expect(trigger.textContent).toContain('Choose a licence');
    expect(trigger.hasAttribute('aria-controls')).toBe(false);
    await click('#trigger');
    const list = get('.cdk-overlay-container [role="listbox"]');
    expect(trigger.getAttribute('aria-expanded')).toBe('true');
    expect(trigger.getAttribute('aria-controls')).toBe(list.id);
    expect(list.getAttribute('aria-label')).toBe('Licence');
  });

  it('works with the keyboard only', async () => {
    const { get, press, host } = await render(Host);
    const trigger = get('#trigger');
    await press(trigger, 'ArrowDown');
    expect(document.activeElement).toBe(options()[0]);
    await press(options()[0], 'ArrowDown');
    expect(document.activeElement).toBe(options()[1]);
    await press(options()[1], 'Enter');
    expect(host.value()).toBe('2');
    expect(trigger.textContent).toContain('Licence two');
    expect(document.activeElement).toBe(trigger);
  });

  it('shows the placeholder again when the page clears the value', async () => {
    const { get, press, host, settle } = await render(Host);
    await press(get('#trigger'), 'Enter');
    await press(options()[0], 'Enter');
    expect(get('#trigger').textContent).toContain('Licence one');
    host.value.set(undefined);
    await settle();
    expect(get('#trigger').textContent).toContain('Choose a licence');
  });

  it('Tab closes the list and does not stop the browser', async () => {
    const { get, press } = await render(Host);
    await press(get('#trigger'), 'Enter');
    const tab = new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true });
    options()[0].dispatchEvent(tab);
    expect(tab.defaultPrevented).toBe(false);
    expect(document.activeElement).toBe(get('#trigger'));
  });

  it('Escape closes the list and keeps the value', async () => {
    const { get, press, host } = await render(Host);
    await press(get('#trigger'), 'Enter');
    await press(options()[0], 'Escape');
    expect(options()).toEqual([]);
    expect(host.value()).toBeUndefined();
    expect(document.activeElement).toBe(get('#trigger'));
  });
});

describe('select with options that change', () => {
  @Component({
    imports: [...SELECT],
    template: `<span id="type-label">Licence type</span>
      <ui-select value="1">
        <button uiSelectTrigger id="trigger" aria-labelledby="type-label">
          <span uiSelectValue placeholder="Choose"></span>
        </button>
        <ng-template uiSelectContent>
          @if (label()) {
            <ui-select-item value="1" [disabled]="disabled()">{{ label() }}</ui-select-item>
          }
        </ng-template>
      </ui-select>`,
  })
  class Host {
    label = signal('Food Primary');
    disabled = signal(false);
  }
  const list = () => document.querySelector<HTMLElement>('.cdk-overlay-container [role="listbox"]');

  it('shows the new text of the selected option while it is closed', async () => {
    const { get, host, settle } = await render(Host);
    expect(get('#trigger').textContent).toContain('Food Primary');
    host.label.set('Restaurant');
    await settle();
    expect(get('#trigger').textContent).toContain('Restaurant');
  });

  it('names the list from aria-labelledby', async () => {
    const { click } = await render(Host);
    await click('#trigger');
    expect(list()!.getAttribute('aria-label')).toBe('Licence type');
  });

  it.each([
    ['is empty', '', false],
    ['has only disabled options', 'Food Primary', true],
  ])('Escape closes the list when it %s', async (_case, label, disabled) => {
    const { get, press, host, settle } = await render(Host);
    host.label.set(label);
    host.disabled.set(disabled);
    await settle();
    await press(get('#trigger'), 'Enter');
    expect(document.activeElement).toBe(list());
    await press(list()!, 'Escape');
    expect(list()).toBeNull();
    expect(document.activeElement).toBe(get('#trigger'));
  });
});

describe('input and text area', () => {
  @Component({
    imports: [Input, Textarea],
    template: `<input uiInput id="input" class="px-6" /><textarea uiTextarea id="area"></textarea>`,
  })
  class Host {}

  it('are native controls with the same border, and a consumer class wins', async () => {
    const { get } = await render(Host);
    expect(get('#input').className).toContain('border-input');
    expect(get('#area').className).toContain('border-input');
    expect(get('#input').className).toContain('h-10');
    expect(get('#input').className).toContain('px-6');
    expect(get('#input').className).not.toContain('px-3');
  });
});
