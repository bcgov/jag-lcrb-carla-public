/** Text input styles. */
import { Directive } from '@angular/core';
import { cn } from '@shared/util/utils';
import { ClassMerge } from '@shared/util/class-merge';

/** Border, focus, error and disabled states of the input, the text area and the select. */
export const FIELD_CLASS =
  'border-input bg-background placeholder:text-muted-foreground hover:border-input-hover focus-visible:border-ring focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring aria-invalid:border-destructive disabled:border-border disabled:bg-disabled disabled:text-disabled-foreground disabled:cursor-not-allowed';

@Directive({ selector: 'input[uiInput]', host: { 'data-slot': 'input' } })
export class Input extends ClassMerge {
  protected baseClass() {
    return cn(
      'file:text-foreground selection:bg-primary selection:text-primary-foreground h-10 w-full min-w-0 rounded-md border px-3 py-1 text-base transition-colors file:inline-flex file:h-7 file:border-0 file:bg-transparent file:text-sm file:font-medium',
      FIELD_CLASS,
    );
  }
}
