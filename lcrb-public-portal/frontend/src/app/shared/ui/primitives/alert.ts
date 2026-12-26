// Alert with four types. An error interrupts a screen reader; the other types wait.
import { Directive, input } from '@angular/core';
import { cva, type VariantProps } from 'class-variance-authority';
import { ClassMerge } from '@shared/util/class-merge';

const alertVariants = cva(
  'relative w-full rounded-md border px-4 py-3 text-base text-foreground grid has-[>svg]:grid-cols-[calc(var(--spacing)*5)_1fr] grid-cols-[0_1fr] has-[>svg]:gap-x-3 gap-y-0.5 items-start [&>svg]:size-5 [&>svg]:translate-y-0.5',
  {
    variants: {
      variant: {
        default: 'bg-bc-info border-bc-info-border [&>svg]:text-bc-info-border',
        success: 'bg-bc-success-bg border-bc-success [&>svg]:text-bc-success',
        warning: 'bg-bc-warning-bg border-bc-warning',
        destructive: 'bg-bc-danger-bg border-destructive [&>svg]:text-destructive',
      },
    },
    defaultVariants: {
      variant: 'default',
    },
  },
);

export type AlertVariant = NonNullable<VariantProps<typeof alertVariants>['variant']>;

@Directive({
  selector: 'div[uiAlert]',
  host: { 'data-slot': 'alert', '[attr.role]': 'variant() === "destructive" ? "alert" : "status"' },
})
export class Alert extends ClassMerge {
  readonly variant = input<AlertVariant | null | undefined>('default');
  protected baseClass() {
    return alertVariants({ variant: this.variant() });
  }
}

@Directive({ selector: 'div[uiAlertTitle]', host: { 'data-slot': 'alert-title' } })
export class AlertTitle extends ClassMerge {
  protected baseClass() {
    return 'col-start-2 min-h-4 font-semibold';
  }
}

@Directive({ selector: 'div[uiAlertDescription]', host: { 'data-slot': 'alert-description' } })
export class AlertDescription extends ClassMerge {
  protected baseClass() {
    return 'col-start-2 grid justify-items-start gap-1 text-base [&_p]:leading-relaxed';
  }
}

export const ALERT = [Alert, AlertTitle, AlertDescription] as const;
