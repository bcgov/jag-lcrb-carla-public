// Switch on a button: [checked] with (checkedChange), [(checked)], or defaultChecked.
import {
  booleanAttribute,
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  output,
} from '@angular/core';
import { cn } from '@shared/util/utils';
import { controllable, injectFlushSync } from './controllable';

@Component({
  selector: 'button[uiSwitch]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    type: 'button',
    role: 'switch',
    'data-slot': 'switch',
    '[attr.aria-checked]': 'controlled.value() ? "true" : "false"',
    '[attr.data-state]': 'state()',
    '[attr.data-disabled]': 'disabled() ? "" : null',
    '[disabled]': 'disabled()',
    '[class]': 'hostClass()',
    '(click)': 'toggle()',
  },
  template: `<span
    data-slot="switch-thumb"
    [attr.data-state]="state()"
    class="bg-background border-input group-hover:border-input-hover data-[state=checked]:border-primary group-disabled:border-border pointer-events-none block size-5 rounded-full border-2 transition-transform data-[state=checked]:translate-x-full data-[state=unchecked]:translate-x-0"
  ></span>`,
})
export class Switch {
  readonly checked = input<boolean | undefined>(undefined);
  readonly defaultChecked = input(false, { transform: booleanAttribute });
  readonly checkedChange = output<boolean>();
  protected readonly controlled = controllable(this.checked, this.defaultChecked, (v) =>
    this.checkedChange.emit(v),
  );
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly userClass = input<string | undefined>(undefined, { alias: 'class' });
  protected readonly state = computed(() => (this.controlled.value() ? 'checked' : 'unchecked'));
  protected readonly hostClass = computed(() =>
    cn(
      'peer group bg-secondary data-[state=checked]:bg-primary relative after:absolute after:-inset-1.5 inline-flex h-5 w-10 shrink-0 items-center rounded-full transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring disabled:cursor-not-allowed disabled:bg-disabled',
      this.userClass(),
    ),
  );
  private readonly flushSync = injectFlushSync();
  protected toggle(): void {
    if (this.disabled()) {
      return;
    }
    this.controlled.set(!this.controlled.value());
    this.flushSync();
  }
}
