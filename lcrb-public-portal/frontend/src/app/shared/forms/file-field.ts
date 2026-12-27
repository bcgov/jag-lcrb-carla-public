// Selects files, or accepts dropped files, and lists them. The page uploads and removes them.
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import type { FieldConfig, FileLimits } from '@domain/forms/flow-config';
import { fileError } from '@domain/forms/flow-rules';
import { Button } from '@shared/ui/primitives/button';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { FlowState } from './flow-state';

@Component({
  selector: 'file-field',
  imports: [Button, LucideIcon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block space-y-2' },
  template: `
    @let id = controlId();
    <label
      class="hover:bg-muted has-focus-visible:outline-ring relative flex cursor-pointer flex-col items-center gap-1 rounded-md border-2 border-dashed px-4 py-6 text-center text-sm transition-colors has-focus-visible:outline-2 has-focus-visible:outline-offset-2"
      [class]="invalid() ? 'border-destructive' : 'border-input'"
      (dragover)="$event.preventDefault()"
      (drop)="drop($event)"
    >
      <span class="font-medium">Drag a file here or browse</span>
      <span [id]="id + '-limits'" class="text-muted-foreground">
        {{ limits().types }} · max file size {{ limits().maxMb }} MB
      </span>
      <input
        #picker
        type="file"
        multiple
        class="sr-only"
        [id]="id"
        [accept]="limits().accept"
        [required]="field().required"
        (change)="select(picker.files)"
        [attr.aria-labelledby]="id + '-label'"
        [attr.aria-invalid]="invalid() ? 'true' : null"
        [attr.aria-describedby]="(describedBy() ?? '') + ' ' + id + '-limits'"
      />
    </label>

    @if (refused().length > 0) {
      <div role="alert" class="text-destructive text-sm">
        @for (message of refused(); track $index) {
          <p>{{ message }}</p>
        }
      </div>
    }

    <div aria-live="polite">
      @if (files().length > 0) {
        <ul class="divide-y rounded-md border">
          @for (file of files(); track file.id) {
            <li class="flex items-center gap-3 px-3 py-2 text-sm">
              @if (file.status === 'uploading') {
                <svg lucide="Loader2" class="size-4 shrink-0 animate-spin" aria-hidden="true"></svg>
              } @else {
                <svg lucide="FileText" class="size-4 shrink-0" aria-hidden="true"></svg>
              }
              <span class="flex-1 break-all">
                {{ file.name }}
                @if (file.status === 'uploading') {
                  <span class="text-muted-foreground block">Uploading…</span>
                } @else if (file.status === 'failed') {
                  <span class="text-destructive block">
                    {{ file.error ?? 'The upload failed.' }}
                  </span>
                }
              </span>
              <button
                uiButton
                variant="outline"
                [attr.aria-label]="'Remove ' + file.name"
                (click)="remove(file.id)"
              >
                Remove
              </button>
            </li>
          }
        </ul>
      }
    </div>
  `,
})
export class FileField {
  readonly field = input.required<FieldConfig>();
  readonly controlId = input.required<string>();
  readonly limits = input.required<FileLimits>();
  readonly invalid = input(false);
  readonly describedBy = input<string | null>(null);

  private readonly state = inject(FlowState);
  private readonly picker = viewChild.required<ElementRef<HTMLInputElement>>('picker');
  protected readonly files = computed(() => this.state.files()[this.field().name] ?? []);
  protected readonly refused = signal<string[]>([]);

  protected select(list: FileList | null | undefined): void {
    const checked = [...(list ?? [])].map((file) => ({
      file,
      error: fileError(file, this.limits()),
    }));
    this.refused.set(checked.flatMap(({ error }) => error ?? []));
    const files = checked.filter(({ error }) => !error).map(({ file }) => file);
    if (files.length > 0) {
      this.state.fileSelected$.next({ field: this.field().name, files });
    }
    // The user can then select the same file again after a failure.
    this.picker().nativeElement.value = '';
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.select(event.dataTransfer?.files);
  }

  protected remove(id: string): void {
    this.state.fileRemoved$.next({ field: this.field().name, id });
    // The button disappears with its file, so the focus needs a new place.
    this.picker().nativeElement.focus();
  }
}
