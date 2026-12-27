// The list of errors at the top of a step. Each line moves the focus to its field.
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ALERT } from '@shared/ui/primitives/alert';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { FlowState } from './flow-state';
import { fieldId } from './form-field';

@Component({
  selector: 'validation-summary',
  imports: [...ALERT, LucideIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let errors = state.blockers();
    @if (errors.length > 0) {
      <div uiAlert variant="destructive" class="mb-6">
        <svg lucide="AlertCircle" aria-hidden="true"></svg>
        <div uiAlertTitle>
          {{ errors.length === 1 ? '1 field needs' : errors.length + ' fields need' }}
          your attention before you can continue
        </div>
        <ul class="col-start-2 mt-2 space-y-1 text-sm">
          @for (e of errors; track e.name) {
            <li>
              <button
                type="button"
                (click)="focusField(e.name)"
                class="focus-visible:outline-ring rounded text-left font-medium underline underline-offset-2 focus-visible:outline-2 focus-visible:outline-offset-2"
              >
                {{ e.label }}
              </button>
              — {{ e.error }}
            </li>
          }
        </ul>
      </div>
    }
  `,
})
export class ValidationSummary {
  protected readonly state = inject(FlowState);

  protected focusField(name: string): void {
    const field = document.getElementById(fieldId(name));
    // A radio group has one item that the Tab key reaches.
    const control = field?.matches('div')
      ? (field.querySelector<HTMLElement>('[tabindex="0"]') ?? field.querySelector('button'))
      : field;
    control?.scrollIntoView({ block: 'center' });
    control?.focus({ preventScroll: true });
  }
}
