/** Button styles. */
import { Directive, input } from '@angular/core';
import { cva, type VariantProps } from 'class-variance-authority';
import { ClassMerge } from '@shared/util/class-merge';

export const buttonVariants = cva(
  "inline-flex items-center justify-center gap-2 max-w-full rounded-md font-medium transition-all disabled:cursor-not-allowed disabled:text-disabled-foreground [&_svg]:pointer-events-none [&_svg:not([class*='size-'])]:size-4 shrink-0 [&_svg]:shrink-0 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring",
  {
    variants: {
      variant: {
        default:
          'bg-primary text-primary-foreground hover:bg-primary-hover active:bg-bc-blue-dark disabled:bg-disabled',
        destructive: 'bg-destructive text-white hover:bg-destructive-hover disabled:bg-disabled',
        outline:
          'border border-input-hover bg-background hover:bg-accent hover:text-accent-foreground active:bg-border disabled:border-border disabled:bg-disabled',
        secondary: 'bg-secondary text-secondary-foreground hover:bg-border disabled:bg-disabled',
        ghost:
          'hover:bg-accent hover:text-accent-foreground active:bg-border disabled:bg-transparent',
        link: 'text-bc-text-link underline underline-offset-4',
      },
      size: {
        default: 'min-h-10 px-4 py-1 text-base has-[>svg]:px-3',
        sm: 'min-h-8 gap-1.5 px-3 py-1 text-sm has-[>svg]:px-2.5',
        lg: 'min-h-12 px-6 py-1 text-base has-[>svg]:px-4',
        icon: 'size-10',
        'icon-sm': 'size-8',
        'icon-lg': 'size-12',
      },
    },
    defaultVariants: {
      variant: 'default',
      size: 'default',
    },
  },
);

export type ButtonVariant = NonNullable<VariantProps<typeof buttonVariants>['variant']>;
export type ButtonSize = NonNullable<VariantProps<typeof buttonVariants>['size']>;

/** `<button uiButton variant="outline" size="sm">` — also on `<a>`. */
@Directive({ selector: 'button[uiButton], a[uiButton]', host: { 'data-slot': 'button' } })
export class Button extends ClassMerge {
  readonly variant = input<ButtonVariant | null | undefined>('default');
  readonly size = input<ButtonSize | null | undefined>('default');
  // The consumer class goes into cva: cn(buttonVariants({ variant, size, className })).
  protected baseClass(): string {
    return buttonVariants({ variant: this.variant(), size: this.size() });
  }
}
