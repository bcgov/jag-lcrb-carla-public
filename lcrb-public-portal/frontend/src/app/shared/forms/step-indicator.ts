// The numbered steps above the form. A small screen shows only the title of the open step.
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { cn } from '@shared/util/utils';
import { FlowState } from './flow-state';

@Component({
  selector: 'step-indicator',
  imports: [LucideIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav aria-label="Steps of the form">
      <ol class="flex flex-wrap gap-2 md:flex-nowrap md:gap-0">
        @for (s of state.steps(); track s.id; let i = $index, last = $last) {
          @let current = i === state.step();
          @let complete = !current && state.isComplete(i);
          <li class="flex items-start" [class.md:flex-1]="!last">
            <button
              type="button"
              (click)="state.goTo(i)"
              [attr.aria-current]="current ? 'step' : null"
              class="focus-visible:outline-ring flex flex-col items-center rounded-md focus-visible:outline-2 focus-visible:outline-offset-2"
            >
              <span [class]="circle(current, complete)">
                @if (complete) {
                  <svg lucide="Check" class="size-5" aria-hidden="true"></svg>
                  <span class="sr-only">Complete: </span>
                } @else {
                  {{ i + 1 }}
                }
              </span>
              <span
                class="sr-only md:not-sr-only md:mt-2 md:max-w-28 md:text-center md:text-sm md:font-medium"
                [class]="current ? 'text-primary' : 'text-muted-foreground'"
              >
                {{ s.title }}
              </span>
            </button>
            @if (!last) {
              <span
                class="mx-2 mt-5 hidden h-0.5 flex-1 md:block"
                [class]="complete ? 'bg-bc-success' : 'bg-border'"
              ></span>
            }
          </li>
        }
      </ol>
      <p class="mt-3 font-medium md:hidden" aria-hidden="true">
        Step {{ state.step() + 1 }} of {{ state.steps().length }}:
        {{ state.steps()[state.step()].title }}
      </p>
    </nav>
  `,
})
export class StepIndicator {
  protected readonly state = inject(FlowState);

  protected circle(current: boolean, complete: boolean): string {
    return cn(
      'flex size-10 items-center justify-center rounded-full border-2 text-sm font-semibold transition-colors',
      complete
        ? 'bg-bc-success border-bc-success text-white'
        : current
          ? 'bg-primary border-primary text-primary-foreground'
          : 'bg-background border-input text-muted-foreground',
    );
  }
}
