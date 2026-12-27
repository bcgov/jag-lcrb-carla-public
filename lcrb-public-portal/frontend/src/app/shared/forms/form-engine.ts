// Shows a step form from its configuration. The page adds the header and the footer, saves the draft and sends the form.
import {
  afterRenderEffect,
  booleanAttribute,
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { outputFromObservable } from '@angular/core/rxjs-interop';
import type { BusinessData } from '@domain/forms/business-fields';
import type {
  Answers,
  FileLimits,
  FlowConfig,
  FlowSection,
  FormFile,
} from '@domain/forms/flow-config';
import { isVisible } from '@domain/forms/flow-rules';
import { PageHero } from '@shared/ui/bc-gov/page-hero';
import { ALERT, type AlertVariant } from '@shared/ui/primitives/alert';
import { ALERT_DIALOG } from '@shared/ui/primitives/alert-dialog';
import { Button } from '@shared/ui/primitives/button';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { Progress } from '@shared/ui/primitives/progress';
import { FlowState, type FormDraft } from './flow-state';
import { FormField } from './form-field';
import { FormSection } from './form-section';
import { StepIndicator } from './step-indicator';
import { ValidationSummary } from './validation-summary';

const COLUMNS = {
  1: 'space-y-6',
  2: 'grid gap-6 md:grid-cols-2',
  3: 'grid gap-6 md:grid-cols-3',
};
const INFO_VARIANT: Record<string, AlertVariant> = {
  info: 'default',
  warning: 'warning',
  success: 'success',
  error: 'destructive',
};

@Component({
  selector: 'form-engine',
  imports: [
    ...ALERT,
    ...ALERT_DIALOG,
    Button,
    FormField,
    FormSection,
    LucideIcon,
    PageHero,
    Progress,
    StepIndicator,
    ValidationSummary,
  ],
  providers: [FlowState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'bg-muted/30 block' },
  template: `
    <div class="bg-background sticky top-0 z-10 border-b">
      <div
        uiProgress
        aria-label="Progress of the form"
        class="h-1 rounded-none"
        [value]="progress()"
      ></div>
    </div>
    <page-hero [title]="config().title" [description]="config().subtitle" />

    <div class="mx-auto max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
      <!-- While the page sends the form, the user cannot change the step or the answers. -->
      <div [attr.inert]="submitting() ? '' : null">
        <step-indicator class="mb-8 block" />

        <div
          #content
          role="group"
          tabindex="-1"
          class="outline-none"
          [attr.aria-label]="contentLabel()"
        >
          <validation-summary />
          <div class="space-y-6">
            @if (state.isReview()) {
              <div uiAlert>
                <svg lucide="Info" aria-hidden="true"></svg>
                <div uiAlertTitle>Review your application</div>
                <div uiAlertDescription>
                  Please confirm the details below are correct before submitting. You can go back to
                  any step to make changes.
                </div>
              </div>
              <form-section title="Summary" description="Information you have entered">
                @if (state.summary().length === 0) {
                  <p class="text-muted-foreground text-sm">
                    No information entered yet. Go back to complete the form.
                  </p>
                } @else {
                  <dl class="divide-y">
                    @for (row of state.summary(); track $index) {
                      <div class="grid gap-1 py-2 text-sm sm:grid-cols-3">
                        <dt class="text-muted-foreground">{{ row.label }}</dt>
                        <dd class="font-medium break-words whitespace-pre-line sm:col-span-2">
                          {{ row.value }}
                        </dd>
                      </div>
                    }
                  </dl>
                }
              </form-section>
              @if (config().fee) {
                <form-section title="Fees">
                  <dl class="space-y-2 text-sm">
                    <div class="flex justify-between">
                      <dt class="text-muted-foreground">Application Fee</dt>
                      <dd class="font-medium">{{ config().fee }}</dd>
                    </div>
                    <div class="flex justify-between border-t pt-2 font-semibold">
                      <dt>Total</dt>
                      <dd>{{ config().fee }}</dd>
                    </div>
                  </dl>
                </form-section>
              }
            } @else if (step().description) {
              <p class="text-muted-foreground">{{ step().description }}</p>
            }

            @for (section of sections(); track section.title) {
              <form-section [title]="section.title" [description]="section.description">
                @if (section.info; as info) {
                  <div uiAlert [variant]="infoVariant(info.variant)">
                    <svg lucide="Info" aria-hidden="true"></svg>
                    @if (info.title) {
                      <div uiAlertTitle>{{ info.title }}</div>
                    }
                    <div uiAlertDescription>{{ info.body }}</div>
                  </div>
                }
                <div [class]="columns(section)">
                  @for (field of fields(section); track field.name) {
                    <form-field [field]="field" [fileLimits]="fileLimits()" />
                  }
                </div>
              </form-section>
            }
          </div>
        </div>
      </div>

      <div class="mt-6 flex flex-wrap items-center justify-between gap-3 border-t pt-6">
        <div>
          @if (state.step() > 0) {
            <button
              uiButton
              variant="outline"
              [disabled]="submitting()"
              (click)="state.goTo(state.step() - 1)"
            >
              Back
            </button>
          }
        </div>
        <div class="flex flex-wrap items-center gap-3">
          @if (showSave()) {
            <button
              uiButton
              variant="outline"
              [disabled]="submitting()"
              (click)="save.emit(state.snapshot())"
            >
              Save & Continue Later
            </button>
          }
          @if (state.isReview()) {
            <button uiButton [disabled]="submitting()" (click)="state.submit()">
              @if (submitting()) {
                <svg lucide="Loader2" class="animate-spin" aria-hidden="true"></svg>
              }
              {{ submitting() ? 'Submitting…' : 'Submit Application' }}
            </button>
          } @else {
            <button uiButton (click)="state.goTo(state.step() + 1)">Next</button>
          }
        </div>
      </div>
    </div>

    <!-- No close with Escape: without a decision, the next save would replace the draft. -->
    <ui-alert-dialog disableClose [state]="state.pendingDraft() ? 'open' : 'closed'">
      <ui-alert-dialog-content *uiAlertDialogPortal>
        <div uiAlertDialogHeader>
          <h2 uiAlertDialogTitle>Continue where you left off?</h2>
          <p uiAlertDialogDescription>
            You have a saved draft of this application{{ draftDetails() }}. Resume it, or start a
            fresh application (this will delete the draft).
          </p>
        </div>
        <div uiAlertDialogFooter>
          <button uiAlertDialogCancel (click)="state.discardDraft()">Start fresh</button>
          <button uiAlertDialogAction (click)="state.resumeDraft()">Resume draft</button>
        </div>
      </ui-alert-dialog-content>
    </ui-alert-dialog>
  `,
})
export class FormEngine {
  protected readonly state = inject(FlowState);

  readonly config = input.required<FlowConfig>();
  /** Known answers, for example the licence number. An answer of the user or the draft wins. */
  readonly prefill = input<Answers>({});
  /** The draft that existed when the page opened. Do not pass later saves back. */
  readonly draft = input<FormDraft | null>(null);
  /** The account of the user: fills the locked fields and the lists of licences and establishments. */
  readonly business = input<BusinessData | null>(null);
  /** The files of each file field, with the state of the upload. */
  readonly files = input<Record<string, FormFile[]>>({});
  readonly fileLimits = input<FileLimits>({
    accept: 'application/pdf,image/*',
    types: 'PDF or image',
    maxMb: 25,
  });
  readonly showSave = input(true, { transform: booleanAttribute });
  /** The page sends the form now. */
  readonly submitting = input(false, { transform: booleanAttribute });

  readonly answersChange = outputFromObservable(this.state.answersChange$);
  readonly stepChange = outputFromObservable(this.state.stepChange$);
  readonly save = output<FormDraft>();
  readonly discardDraft = outputFromObservable(this.state.discardDraft$);
  readonly submitForm = outputFromObservable(this.state.submitForm$);
  /** The question for the assistant. */
  readonly askAssistant = outputFromObservable(this.state.askAssistant$);

  /** The page uploads the files and adds them to `files`. */
  readonly fileSelected = outputFromObservable(this.state.fileSelected$);
  readonly fileRemoved = outputFromObservable(this.state.fileRemoved$);

  private readonly content = viewChild.required<ElementRef<HTMLElement>>('content');
  protected readonly step = computed(() => this.state.steps()[this.state.step()]);
  protected readonly sections = computed(() =>
    this.step().sections.filter((section) => isVisible(section, this.state.answers())),
  );
  protected readonly progress = computed(
    () => ((this.state.step() + 1) / this.state.steps().length) * 100,
  );
  protected readonly contentLabel = computed(
    () => `Step ${this.state.step() + 1} of ${this.state.steps().length}: ${this.step().title}`,
  );
  protected readonly draftDetails = computed(() => {
    const { savedAt, step = 0 } = this.state.pendingDraft() ?? {};
    const date = savedAt
      ? ` from ${new Date(savedAt).toLocaleDateString('en-CA', { dateStyle: 'long' })}`
      : '';
    const paused = step > 0 ? `, paused at step ${step + 1} of ${this.state.steps().length}` : '';
    return date + paused;
  });

  constructor() {
    this.state.config = this.config;
    this.state.prefill = this.prefill;
    this.state.draft = this.draft;
    this.state.business = this.business;
    this.state.files = this.files;

    // After a step change, the keyboard and the screen reader start at the top of the new step.
    let shown: number | undefined;
    afterRenderEffect(() => {
      const step = this.state.step();
      if (shown !== undefined && shown !== step) {
        window.scrollTo({ top: 0 });
        this.content().nativeElement.focus({ preventScroll: true });
      }
      shown = step;
    });
  }

  protected fields(section: FlowSection) {
    return section.fields.filter((field) => isVisible(field, this.state.answers()));
  }

  protected columns(section: FlowSection): string {
    return COLUMNS[section.columns ?? 1];
  }

  protected infoVariant(variant = 'info'): AlertVariant {
    return INFO_VARIANT[variant];
  }
}
