import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';

const STATUS_COLORS: Record<string, string> = {
  'In Review': 'bg-blue-100 text-blue-800',
  'Renewal Due': 'bg-yellow-100 text-yellow-800',
  Draft: 'bg-gray-100 text-gray-800',
  Approved: 'bg-green-100 text-green-800',
  Pending: 'bg-orange-100 text-orange-800',
};

// Recent activity row on the `<a>` itself so the link stays a direct child of the `divide-y` list.
@Component({
  selector: 'a[dashboardActivityItem]',
  imports: [LucideIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.href]': 'href()',
    class: 'flex items-center justify-between p-4 hover:bg-muted/50 transition-colors',
  },
  template: `
    <div class="flex items-center gap-4">
      <div [attr.class]="iconClass()">
        @if (type() === 'application') {
          <svg lucide="FileText" class="h-5 w-5"></svg>
        }
        @if (type() === 'licence') {
          <svg lucide="FileText" class="h-5 w-5"></svg>
        }
      </div>
      <div>
        <div class="font-medium text-foreground">{{ title() }}</div>
        <div class="text-sm text-muted-foreground">{{ date() }}</div>
      </div>
    </div>
    <span
      [attr.class]="
        'text-xs font-medium px-2.5 py-1 rounded-full ' + (statusColors[status()] || 'bg-gray-100')
      "
      >{{ status() }}</span
    >
  `,
})
export class ActivityItem {
  readonly type = input.required<'application' | 'licence'>();
  readonly title = input.required<string>();
  readonly status = input.required<string>();
  readonly date = input.required<string>();
  readonly href = input.required<string>();
  protected readonly statusColors = STATUS_COLORS;
  protected readonly iconClass = computed(
    () =>
      `w-10 h-10 rounded-full flex items-center justify-center ${
        this.type() === 'application'
          ? 'bg-[#013366]/10 text-[#013366]'
          : this.type() === 'licence'
            ? 'bg-[#2E8540]/10 text-[#2E8540]'
            : 'bg-[#FCBA19]/20 text-[#013366]'
      }`,
  );
}
