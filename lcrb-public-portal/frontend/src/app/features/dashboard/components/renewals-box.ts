/** Upcoming renewals box; colour and message follow the nearest expiry. */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { IconName } from '@shared/ui/primitives/icons';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { path } from '@/app/route-registry';

type RenewalStatus = 'expired' | 'soon' | 'ok';

function getRenewalSummary(licences: { expiryDate: string }[]) {
  const now = new Date();
  const thirtyDaysMs = 30 * 24 * 60 * 60 * 1000;

  let expired = 0;
  let soon = 0;

  for (const licence of licences) {
    const expiry = new Date(licence.expiryDate);
    const diff = expiry.getTime() - now.getTime();
    if (diff < 0) {
      expired += 1;
    } else if (diff <= thirtyDaysMs) {
      soon += 1;
    }
  }

  const status: RenewalStatus = expired > 0 ? 'expired' : soon > 0 ? 'soon' : 'ok';
  return { expired, soon, status, total: expired + soon };
}

@Component({
  selector: 'renewals-box',
  imports: [LucideIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
  template: `
    <a
      [href]="path('licences.list') + '?filter=renewal'"
      [attr.class]="
        'flex items-center gap-4 text-left p-5 rounded-lg border transition-shadow hover:shadow-md ' +
        view().config.container
      "
    >
      <div
        [attr.class]="
          'shrink-0 w-12 h-12 rounded-full flex items-center justify-center ' +
          view().config.iconWrap
        "
      >
        <svg [lucide]="view().config.icon" class="h-6 w-6"></svg>
      </div>
      <div class="flex-1">
        <div [attr.class]="'font-semibold ' + view().config.title">{{ view().config.heading }}</div>
        <div [attr.class]="'text-sm mt-0.5 ' + view().config.body">{{ view().config.message }}</div>
      </div>
      @if (view().total > 0) {
        <div [attr.class]="'shrink-0 text-3xl font-bold ' + view().config.title">
          {{ view().total }}
        </div>
      }
    </a>
  `,
})
export class RenewalsBox {
  protected readonly path = path;
  readonly licences = input.required<{ expiryDate: string }[]>();

  protected readonly view = computed(() => {
    const { expired, soon, status, total } = getRenewalSummary(this.licences());
    const config: Record<
      RenewalStatus,
      {
        container: string;
        iconWrap: string;
        title: string;
        body: string;
        icon: IconName;
        heading: string;
        message: string;
      }
    > = {
      expired: {
        container: 'bg-red-50 border-red-300',
        iconWrap: 'bg-red-100 text-red-700',
        title: 'text-red-900',
        body: 'text-red-800',
        icon: 'AlertTriangle',
        heading: `${expired} licence${expired === 1 ? '' : 's'} ${expired === 1 ? 'has' : 'have'} expired`,
        message:
          soon > 0
            ? `Renew immediately. ${soon} more ${soon === 1 ? 'is' : 'are'} due within 30 days.`
            : 'Renew immediately to avoid an interruption to your operations.',
      },
      soon: {
        container: 'bg-orange-50 border-orange-300',
        iconWrap: 'bg-orange-100 text-orange-700',
        title: 'text-orange-900',
        body: 'text-orange-800',
        icon: 'CalendarClock',
        heading: `${soon} licence${soon === 1 ? '' : 's'} up for renewal`,
        message: 'Due within the next 30 days. Renew now to stay compliant.',
      },
      ok: {
        container: 'bg-green-50 border-green-300',
        iconWrap: 'bg-green-100 text-green-700',
        title: 'text-green-900',
        body: 'text-green-800',
        icon: 'CheckCircle2',
        heading: 'No renewals needed',
        message: 'All of your licences are current. Nothing is nearing expiry.',
      },
    };
    return { config: config[status], total };
  });
}
