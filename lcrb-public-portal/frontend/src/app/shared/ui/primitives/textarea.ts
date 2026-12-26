// Text area styles.
import { Directive } from '@angular/core';
import { cn } from '@shared/util/utils';
import { ClassMerge } from '@shared/util/class-merge';
import { FIELD_CLASS } from './input';

@Directive({ selector: 'textarea[uiTextarea]', host: { 'data-slot': 'textarea' } })
export class Textarea extends ClassMerge {
  protected baseClass() {
    return cn(
      'flex field-sizing-content min-h-20 w-full rounded-md border px-3 py-2 text-base transition-colors',
      FIELD_CLASS,
    );
  }
}
