// A card with a blue title bar.
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'form-section',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'bg-card block rounded-lg border' },
  template: `
    <div class="bg-bc-blue-light rounded-t-lg px-4 py-3 sm:px-6 text-white">
      <h2 class="font-semibold">{{ title() }}</h2>
      @if (description()) {
        <p class="mt-1 text-sm">{{ description() }}</p>
      }
    </div>
    <div class="space-y-6 p-4 sm:p-6"><ng-content /></div>
  `,
})
export class FormSection {
  readonly title = input.required<string>();
  readonly description = input<string | undefined>(undefined);
}
