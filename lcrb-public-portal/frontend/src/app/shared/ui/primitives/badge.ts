// Badge styles.
import { Directive, input } from '@angular/core';
import { cva, type VariantProps } from 'class-variance-authority';
import { ClassMerge } from '@shared/util/class-merge';

export const badgeVariants = cva(
  'inline-flex items-center justify-center rounded-md border px-2 py-0.5 text-xs font-medium w-fit whitespace-nowrap shrink-0 [&>svg]:size-3 gap-1 [&>svg]:pointer-events-none transition-colors overflow-hidden focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring',
  {
    variants: {
      variant: {
        default:
          'border-transparent bg-primary text-primary-foreground [a&]:hover:bg-primary-hover',
        secondary: 'border-transparent bg-secondary text-secondary-foreground [a&]:hover:bg-border',
        destructive: 'border-transparent bg-destructive text-white [a&]:hover:bg-destructive-hover',
        outline:
          'border-input text-foreground [a&]:hover:bg-accent [a&]:hover:text-accent-foreground',
      },
    },
    defaultVariants: {
      variant: 'default',
    },
  },
);

export type BadgeVariant = NonNullable<VariantProps<typeof badgeVariants>['variant']>;

/** `<span uiBadge variant="outline">` — also on `<a>`. */
@Directive({ selector: 'span[uiBadge], a[uiBadge]', host: { 'data-slot': 'badge' } })
export class Badge extends ClassMerge {
  readonly variant = input<BadgeVariant | null | undefined>('default');
  protected baseClass(): string {
    return badgeVariants({ variant: this.variant() });
  }
}
