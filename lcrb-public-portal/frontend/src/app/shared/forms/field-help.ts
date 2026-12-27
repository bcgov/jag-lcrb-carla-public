// The "?" next to a label: the explanation of the field and a link to the assistant.
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { FieldConfig } from '@domain/forms/flow-config';
import { Button } from '@shared/ui/primitives/button';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { POPOVER } from '@shared/ui/primitives/popover';
import { FlowState } from './flow-state';

@Component({
  selector: 'field-help',
  imports: [Button, LucideIcon, ...POPOVER],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
  template: `
    <ui-popover align="start">
      <button
        uiPopoverTrigger
        type="button"
        class="text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:outline-ring relative inline-flex size-5 shrink-0 items-center justify-center rounded-full transition-colors after:absolute after:-inset-1.5 focus-visible:outline-2 focus-visible:outline-offset-2"
        [attr.aria-label]="ariaLabel()"
      >
        <svg lucide="CircleHelp" class="size-4" aria-hidden="true"></svg>
      </button>
      <div uiPopoverContent *uiPopoverPortal class="w-80 max-w-full text-sm leading-relaxed">
        <p class="mb-1 font-semibold">{{ field().label }}</p>
        <p class="text-muted-foreground">{{ field().help }}</p>
        <button
          uiButton
          type="button"
          variant="link"
          class="mt-2 h-auto p-0 text-sm whitespace-normal"
          (click)="ask()"
        >
          <svg lucide="Sparkles" aria-hidden="true"></svg>
          Ask the assistant about this
        </button>
      </div>
    </ui-popover>
  `,
})
export class FieldHelp {
  readonly field = input.required<FieldConfig>();
  private readonly state = inject(FlowState);
  protected readonly ariaLabel = computed(() => `What does "${this.field().label}" mean?`);

  protected ask(): void {
    this.state.askAssistant$.next(
      `Can you explain "${this.field().label}" in the context of my application, and what I should enter here?`,
    );
  }
}
