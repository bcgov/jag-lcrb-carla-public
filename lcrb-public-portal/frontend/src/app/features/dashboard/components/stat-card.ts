import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Dashboard stat card. */
@Component({
  selector: 'dashboard-stat-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
  template: `
    <a [attr.href]="href()" [attr.class]="linkClass()">
      <div class="text-3xl font-bold text-primary">{{ value() }}</div>
      <div class="text-sm text-muted-foreground mt-1">{{ label() }}</div>
    </a>
  `,
})
export class StatCard {
  readonly label = input.required<string>();
  readonly value = input.required<string>();
  readonly href = input.required<string>();
  readonly highlight = input(false);
  protected readonly linkClass = computed(
    () =>
      `block p-6 rounded-lg border transition-colors hover:border-primary ${
        this.highlight() ? 'bg-bc-warning-bg border-bc-warning' : 'bg-white'
      }`,
  );
}
