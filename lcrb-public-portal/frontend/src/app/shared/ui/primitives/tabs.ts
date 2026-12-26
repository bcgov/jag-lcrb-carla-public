// Tabs with [(value)] on the root; only the active panel is in the page. Angular still creates the content of the other panels.
import {
  afterRenderEffect,
  booleanAttribute,
  ChangeDetectionStrategy,
  Component,
  computed,
  contentChildren,
  Directive,
  ElementRef,
  forwardRef,
  inject,
  input,
  model,
  signal,
} from '@angular/core';
import { cn } from '@shared/util/utils';
import { ClassMerge } from '@shared/util/class-merge';

let tabsId = 0;

@Directive({
  selector: 'div[uiTabs]',
  host: {
    'data-slot': 'tabs',
    'data-orientation': 'horizontal',
    dir: 'ltr',
    '[class]': 'hostClass()',
  },
})
export class Tabs {
  readonly value = model<string | undefined>(undefined);
  readonly userClass = input<string | undefined>(undefined, { alias: 'class' });
  readonly baseId = `ui-tabs-${++tabsId}`;
  protected readonly hostClass = computed(() => cn('flex flex-col gap-2', this.userClass()));
  private readonly triggers = contentChildren(
    forwardRef(() => TabsTrigger),
    { descendants: true },
  );
  /** The one tab that the Tab key reaches: the open tab, or the first enabled one. */
  readonly tabStop = signal<TabsTrigger | undefined>(undefined);

  constructor() {
    afterRenderEffect(() => {
      const enabled = this.triggers().filter((trigger) => !trigger.disabled());
      this.tabStop.set(enabled.find((t) => t.value() === this.value()) ?? enabled[0]);
    });
  }
}

@Directive({
  selector: 'div[uiTabsList]',
  host: {
    role: 'tablist',
    'data-slot': 'tabs-list',
    'aria-orientation': 'horizontal',
    'data-orientation': 'horizontal',
    tabindex: '-1',
    '(keydown)': 'onKeydown($event)',
  },
})
export class TabsList extends ClassMerge {
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected baseClass() {
    return 'bg-secondary text-muted-foreground inline-flex min-h-11 w-fit max-w-full flex-wrap items-stretch justify-center rounded-lg p-1';
  }
  /** Arrow keys move the focus and open the tab. */
  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') {
      return;
    }
    const tabs = Array.from(
      this.el.querySelectorAll<HTMLButtonElement>('button[role="tab"]:not([disabled])'),
    );
    const current = tabs.indexOf(document.activeElement as HTMLButtonElement);
    if (current === -1) {
      return;
    }
    event.preventDefault();
    const next =
      tabs[(current + (event.key === 'ArrowRight' ? 1 : -1) + tabs.length) % tabs.length];
    next.focus();
    next.click();
  }
}

@Directive({
  selector: 'button[uiTabsTrigger]',
  host: {
    type: 'button',
    role: 'tab',
    'data-slot': 'tabs-trigger',
    'data-orientation': 'horizontal',
    '[attr.id]': 'tabs.baseId + "-trigger-" + value()',
    '[attr.aria-controls]': 'tabs.baseId + "-content-" + value()',
    '[attr.aria-selected]': 'active() ? "true" : "false"',
    '[attr.data-state]': 'active() ? "active" : "inactive"',
    '[attr.tabindex]': 'tabs.tabStop() === this ? 0 : -1',
    '[disabled]': 'disabled()',
    '(mousedown)': 'onMousedown($event)',
    '(click)': 'tabs.value.set(value())',
  },
})
export class TabsTrigger extends ClassMerge {
  protected readonly tabs = inject(Tabs);
  readonly value = input.required<string>();
  readonly disabled = input(false, { transform: booleanAttribute });
  protected readonly active = computed(() => this.tabs.value() === this.value());
  protected onMousedown(event: MouseEvent): void {
    if (event.button === 0 && !event.ctrlKey) {
      this.tabs.value.set(this.value());
    }
  }
  protected baseClass() {
    return "data-[state=active]:bg-background data-[state=active]:border-input text-foreground inline-flex min-h-9 flex-1 items-center justify-center gap-1.5 rounded-md border border-transparent px-3 py-1 text-base font-medium whitespace-nowrap transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring disabled:cursor-not-allowed disabled:text-disabled-foreground [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-4";
  }
}

/** `<div uiTabsContent value="x">` — rendered only while active. */
@Component({
  selector: 'div[uiTabsContent]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'tabpanel',
    'data-slot': 'tabs-content',
    'data-orientation': 'horizontal',
    tabindex: '0',
    '[attr.id]': 'tabs.baseId + "-content-" + value()',
    '[attr.aria-labelledby]': 'tabs.baseId + "-trigger-" + value()',
    '[attr.data-state]': 'active() ? "active" : "inactive"',
    '[hidden]': '!active()',
    '[class]': 'hostClass()',
  },
  template: `@if (active()) {
    <ng-content />
  }`,
})
export class TabsContent {
  protected readonly tabs = inject(Tabs);
  readonly value = input.required<string>();
  readonly userClass = input<string | undefined>(undefined, { alias: 'class' });
  protected readonly active = computed(() => this.tabs.value() === this.value());
  protected readonly hostClass = computed(() =>
    cn(
      'flex-1 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring',
      this.userClass(),
    ),
  );
}

export const TABS = [Tabs, TabsList, TabsTrigger, TabsContent] as const;
