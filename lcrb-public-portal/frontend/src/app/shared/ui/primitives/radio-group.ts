// Radio group on buttons: arrow keys move and select. [value] with (valueChange), [(value)], or defaultValue.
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
  output,
  signal,
} from '@angular/core';
import { cn } from '@shared/util/utils';
import { controllable, injectFlushSync } from './controllable';

@Directive({
  selector: 'div[uiRadioGroup]',
  host: {
    role: 'radiogroup',
    'data-slot': 'radio-group',
    '[class]': 'hostClass()',
    '(keydown)': 'onKeydown($event)',
  },
})
export class RadioGroup {
  readonly value = input<string | undefined>(undefined);
  readonly defaultValue = input<string | undefined>(undefined);
  readonly valueChange = output<string | undefined>();
  /** The selected value: the binding if bound, otherwise the group's own state. */
  readonly state = controllable(this.value, this.defaultValue, (v) => this.valueChange.emit(v));
  readonly userClass = input<string | undefined>(undefined, { alias: 'class' });
  private readonly items = contentChildren(
    forwardRef(() => RadioGroupItem),
    { descendants: true },
  );
  /** The one item that the Tab key reaches: the selected item, or the first enabled one. */
  readonly tabStop = signal<RadioGroupItem | undefined>(undefined);
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly hostClass = computed(() => cn('grid gap-3', this.userClass()));

  constructor() {
    afterRenderEffect(() => {
      const enabled = this.items().filter((item) => !item.disabled());
      this.tabStop.set(enabled.find((item) => item.value() === this.state.value()) ?? enabled[0]);
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    const keys = ['ArrowDown', 'ArrowRight', 'ArrowUp', 'ArrowLeft'];
    if (!keys.includes(event.key)) {
      return;
    }
    const items = Array.from(
      this.el.querySelectorAll<HTMLButtonElement>('button[role="radio"]:not([disabled])'),
    );
    const current = items.indexOf(document.activeElement as HTMLButtonElement);
    if (current === -1) {
      return;
    }
    event.preventDefault();
    const step = event.key === 'ArrowDown' || event.key === 'ArrowRight' ? 1 : -1;
    const next = items[(current + step + items.length) % items.length];
    next.focus();
    next.click();
  }
}

@Component({
  selector: 'button[uiRadioGroupItem]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    type: 'button',
    role: 'radio',
    'data-slot': 'radio-group-item',
    '[attr.aria-checked]': 'checked() ? "true" : "false"',
    '[attr.data-state]': 'checked() ? "checked" : "unchecked"',
    '[attr.data-disabled]': 'disabled() ? "" : null',
    '[attr.tabindex]': 'group.tabStop() === this ? 0 : -1',
    '[disabled]': 'disabled()',
    '[class]': 'hostClass()',
    '(click)': 'select()',
  },
  template: '',
})
export class RadioGroupItem {
  protected readonly group = inject(RadioGroup);
  readonly value = input.required<string>();
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly userClass = input<string | undefined>(undefined, { alias: 'class' });
  protected readonly checked = computed(() => this.group.state.value() === this.value());
  protected readonly hostClass = computed(() =>
    cn(
      'peer border-input bg-background hover:border-input-hover data-[state=checked]:border-[5px] data-[state=checked]:border-primary aria-invalid:border-destructive relative after:absolute after:-inset-1.5 aspect-square size-4 shrink-0 rounded-full border transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring disabled:cursor-not-allowed disabled:border-input disabled:bg-disabled disabled:text-disabled-foreground',
      this.userClass(),
    ),
  );
  private readonly flushSync = injectFlushSync();
  protected select(): void {
    if (this.disabled()) {
      return;
    }
    this.group.state.set(this.value());
    this.flushSync();
  }
}

export const RADIO_GROUP = [RadioGroup, RadioGroupItem] as const;
