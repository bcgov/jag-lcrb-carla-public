// One field of a form: the label, the help, the control for its type, and its hint, warning or error.
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { FieldConfig, FileLimits } from '@domain/forms/flow-config';
import { fieldWarning, optionsOf } from '@domain/forms/flow-rules';
import { Checkbox } from '@shared/ui/primitives/checkbox';
import { Input } from '@shared/ui/primitives/input';
import { Label } from '@shared/ui/primitives/label';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { RADIO_GROUP } from '@shared/ui/primitives/radio-group';
import { SELECT } from '@shared/ui/primitives/select';
import { Textarea } from '@shared/ui/primitives/textarea';
import { FieldHelp } from './field-help';
import { FileField } from './file-field';
import { FlowState } from './flow-state';

/** The id of the control, or of the group of controls, of a field. */
export const fieldId = (name: string): string => `field-${name}`;

@Component({
  selector: 'form-field',
  imports: [
    Checkbox,
    FieldHelp,
    FileField,
    Input,
    Label,
    LucideIcon,
    ...RADIO_GROUP,
    ...SELECT,
    Textarea,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block min-w-0 space-y-2' },
  template: `
    @let f = field();
    @if (f.readBefore; as text) {
      <div
        role="region"
        tabindex="0"
        [attr.aria-label]="text.title"
        class="bg-muted focus-visible:outline-ring max-h-64 overflow-y-auto rounded-md border p-4 text-sm focus-visible:outline-2 focus-visible:outline-offset-2"
      >
        <p class="mb-2 font-semibold">{{ text.title }}</p>
        @for (p of text.paragraphs; track $index) {
          <p class="mb-2">
            @if (p.heading) {
              <strong>{{ p.heading }}</strong>
            }
            {{ p.text }}
          </p>
        }
      </div>
    }

    @if (f.type === 'checkbox') {
      <div class="flex items-start gap-2">
        <button
          uiCheckbox
          class="mt-1"
          [id]="id()"
          [checked]="value() === true"
          (checkedChange)="choose($event)"
          [attr.aria-labelledby]="id() + '-label'"
          [attr.aria-required]="f.required ? 'true' : null"
          [attr.aria-invalid]="error() ? 'true' : null"
          [attr.aria-describedby]="describedBy()"
        ></button>
        <label uiLabel [for]="id()" class="block text-base leading-relaxed font-normal">
          <span [id]="id() + '-label'">{{ f.label }}</span>
          @if (f.required) {
            <span class="text-destructive ml-1" aria-hidden="true">*</span>
          }
        </label>
        @if (f.help) {
          <field-help [field]="f" />
        }
      </div>
    } @else {
      <div class="flex items-center gap-1.5">
        <label uiLabel [attr.for]="isGroup() ? null : id()" class="block leading-normal">
          <span [id]="id() + '-label'">{{ f.label }}</span>
          @if (f.required) {
            <span class="text-destructive ml-1" aria-hidden="true">*</span>
          }
        </label>
        @if (f.help) {
          <field-help [field]="f" />
        }
      </div>
    }

    @switch (f.locked ? 'locked' : f.type) {
      @case ('checkbox') {}
      @case ('locked') {
        <div class="relative">
          <input
            uiInput
            readonly
            class="bg-muted text-muted-foreground pr-9"
            [id]="id()"
            [value]="f.locked!.text"
            [attr.aria-labelledby]="id() + '-label'"
            [attr.aria-describedby]="describedBy()"
          />
          <svg
            lucide="Lock"
            class="text-muted-foreground pointer-events-none absolute top-3 right-3 size-4"
            aria-hidden="true"
          ></svg>
        </div>
      }
      @case ('file') {
        <file-field
          [field]="f"
          [controlId]="id()"
          [limits]="fileLimits()"
          [invalid]="!!error()"
          [describedBy]="describedBy()"
        />
      }
      @case ('textarea') {
        <textarea
          uiTextarea
          rows="4"
          [id]="id()"
          [value]="value() ?? ''"
          [attr.placeholder]="f.placeholder"
          (input)="write($event)"
          (blur)="state.touch(f.name)"
          [attr.aria-required]="f.required ? 'true' : null"
          [attr.aria-invalid]="error() ? 'true' : null"
          [attr.aria-describedby]="describedBy()"
        ></textarea>
      }
      @case ('select') {
        <ui-select [value]="textValue()" (valueChange)="choose($event ?? '')">
          <button
            uiSelectTrigger
            class="w-full"
            [id]="id()"
            [attr.aria-labelledby]="id() + '-label'"
            [attr.aria-required]="f.required ? 'true' : null"
            [attr.aria-invalid]="error() ? 'true' : null"
            [attr.aria-describedby]="describedBy()"
          >
            <span uiSelectValue [placeholder]="f.placeholder ?? 'Select an option'"></span>
          </button>
          <ng-template uiSelectContent>
            @for (o of options(); track o.value) {
              <ui-select-item [value]="o.value">{{ o.label }}</ui-select-item>
            }
          </ng-template>
        </ui-select>
      }
      @case ('radio') {
        <div
          uiRadioGroup
          [id]="id()"
          [value]="textValue()"
          (valueChange)="choose($event)"
          [attr.aria-labelledby]="id() + '-label'"
          [attr.aria-required]="f.required ? 'true' : null"
          [attr.aria-invalid]="error() ? 'true' : null"
          [attr.aria-describedby]="describedBy()"
        >
          @for (o of options(); track o.value) {
            <div class="flex items-start gap-2">
              <button
                uiRadioGroupItem
                class="mt-0.5"
                [class]="error() ? 'border-destructive' : ''"
                [value]="o.value"
                [id]="id() + '-' + o.value"
              ></button>
              <label uiLabel [for]="id() + '-' + o.value" class="text-base font-normal">
                {{ o.label }}
              </label>
            </div>
          }
        </div>
      }
      @case ('checkbox-group') {
        <div
          role="group"
          class="grid gap-3"
          [id]="id()"
          [attr.aria-labelledby]="id() + '-label'"
          [attr.aria-describedby]="describedBy()"
        >
          @for (o of options(); track o.value) {
            <div class="flex items-start gap-2">
              <button
                uiCheckbox
                class="mt-0.5"
                [id]="id() + '-' + o.value"
                [checked]="selected().includes(o.value)"
                (checkedChange)="toggle(o.value, $event)"
                [attr.aria-invalid]="error() ? 'true' : null"
              ></button>
              <label uiLabel [for]="id() + '-' + o.value" class="text-base font-normal">
                {{ o.label }}
              </label>
            </div>
          }
        </div>
      }
      @default {
        <input
          uiInput
          [id]="id()"
          [type]="f.type"
          [value]="value() ?? ''"
          [attr.placeholder]="f.placeholder"
          (input)="write($event)"
          (blur)="state.touch(f.name)"
          [attr.aria-required]="f.required ? 'true' : null"
          [attr.aria-invalid]="error() ? 'true' : null"
          [attr.aria-describedby]="describedBy()"
        />
      }
    }

    @if (error()) {
      <p [id]="id() + '-error'" class="text-destructive flex items-start gap-1.5 text-sm">
        <svg lucide="AlertCircle" class="mt-0.5 size-4 shrink-0" aria-hidden="true"></svg>
        {{ error() }}
      </p>
    } @else {
      @if (f.hint) {
        <p [id]="id() + '-hint'" class="text-muted-foreground text-sm">{{ f.hint }}</p>
      }
      @if (warning()) {
        <p
          role="status"
          [id]="id() + '-warning'"
          class="bg-bc-warning-bg text-foreground flex items-start gap-1.5 rounded-md px-3 py-2 text-sm"
        >
          <svg lucide="AlertCircle" class="mt-0.5 size-4 shrink-0" aria-hidden="true"></svg>
          {{ warning() }}
        </p>
      }
    }
  `,
})
export class FormField {
  readonly field = input.required<FieldConfig>();
  readonly fileLimits = input.required<FileLimits>();
  protected readonly state = inject(FlowState);

  protected readonly id = computed(() => fieldId(this.field().name));
  protected readonly value = computed(() => this.state.answers()[this.field().name]);
  protected readonly textValue = computed(() => String(this.value() ?? ''));
  /** Without the old values that are no longer an option, because the user cannot clear them. */
  protected readonly selected = computed(() => {
    const value = this.value();
    return Array.isArray(value)
      ? value.map(String).filter((v) => this.options().some((o) => o.value === v))
      : [];
  });
  protected readonly options = computed(() => optionsOf(this.field()));
  protected readonly isGroup = computed(() =>
    ['radio', 'checkbox-group'].includes(this.field().type),
  );
  protected readonly error = computed(() => this.state.errorOf(this.field().name));
  protected readonly warning = computed(() => fieldWarning(this.field(), this.state.answers()));
  protected readonly describedBy = computed(() => {
    const parts = this.error()
      ? ['error']
      : [this.field().hint && 'hint', this.warning() && 'warning'].filter(Boolean);
    return parts.map((part) => `${this.id()}-${part}`).join(' ') || null;
  });

  protected write(event: Event): void {
    this.state.setAnswer(this.field().name, (event.target as HTMLInputElement).value);
  }

  protected choose(value: unknown): void {
    this.state.setAnswer(this.field().name, value);
    this.state.touch(this.field().name);
  }

  protected toggle(value: string, on: boolean): void {
    this.choose(on ? [...this.selected(), value] : this.selected().filter((v) => v !== value));
  }
}
