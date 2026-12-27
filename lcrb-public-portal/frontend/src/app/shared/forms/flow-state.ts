// The state of one open form: the answers, the step and the errors. The page saves and sends.
import { computed, Injectable, linkedSignal, type Signal } from '@angular/core';
import { toast } from '@spartan-ng/brain/sonner';
import { Subject } from 'rxjs';
import { linkedAnswers, withBusinessData, type BusinessData } from '@domain/forms/business-fields';
import {
  REVIEW_STEP,
  type Answers,
  type FlowConfig,
  type FormFile,
} from '@domain/forms/flow-config';
import {
  stepErrors,
  summaryRows,
  visibleFields,
  withoutHidden,
  type SummaryRow,
} from '@domain/forms/flow-rules';

/** The answers that the user entered, and the open step. The page saves this as a draft and gives it back later. */
export interface FormDraft {
  answers: Answers;
  step: number;
  /** The time of the save. The question about the draft shows its date. */
  savedAt?: string;
}

/** Only the answers of the fields that show. */
export interface FormSubmission {
  answers: Answers;
  summary: SummaryRow[];
}

interface Progress {
  edits: Answers;
  step: number;
  furthest: number;
  touched: Record<string, boolean>;
  attempted: boolean;
  draftDecided: boolean;
}

const START: Progress = {
  edits: {},
  step: 0,
  furthest: 0,
  touched: {},
  attempted: false,
  draftDecided: false,
};

@Injectable()
export class FlowState {
  /** The engine connects its inputs here. */
  config!: Signal<FlowConfig>;
  prefill!: Signal<Answers>;
  draft!: Signal<FormDraft | null>;
  business!: Signal<BusinessData | null>;
  files!: Signal<Record<string, FormFile[]>>;

  readonly answersChange$ = new Subject<FormDraft>();
  readonly stepChange$ = new Subject<FormDraft>();
  readonly discardDraft$ = new Subject<void>();
  readonly submitForm$ = new Subject<FormSubmission>();
  readonly askAssistant$ = new Subject<string>();
  readonly fileSelected$ = new Subject<{ field: string; files: File[] }>();
  readonly fileRemoved$ = new Subject<{ field: string; id: string }>();

  // A separate signal, so the same form as a new object does not start again and lose the answers.
  private readonly formId = computed(() => this.config().id);
  // A different form in the same page starts again from the first step.
  private readonly progress = linkedSignal<string, Progress>({
    source: this.formId,
    computation: () => START,
  });
  /** What the user entered, with the known answers. A draft has these answers. */
  private readonly entered = computed<Answers>(() => {
    const withLinked = (answers: Answers): Answers =>
      Object.assign(
        {},
        ...Object.entries(answers).map(([name, v]) => linkedAnswers(name, v, this.business())),
        answers,
      );
    // The licence of the user also decides the establishment, so its link wins over a known answer.
    return { ...withLinked(this.prefill()), ...withLinked(this.progress().edits) };
  });

  readonly steps = computed(() => [
    ...withBusinessData(this.config().steps, this.business(), this.entered()),
    REVIEW_STEP,
  ]);
  /** The account and the page own the locked values and the files, so these always win. */
  private readonly allAnswers = computed<Answers>(() => {
    const owned: Answers = {};
    for (const field of this.steps().flatMap((s) => s.sections.flatMap((c) => c.fields))) {
      if (field.locked) {
        owned[field.name] = field.locked.value;
      } else if (field.type === 'file') {
        owned[field.name] = this.files()[field.name] ?? [];
      }
    }
    return { ...this.entered(), ...owned };
  });
  readonly step = computed(() => this.progress().step);
  readonly isReview = computed(() => this.step() === this.steps().length - 1);
  readonly answers = computed(() => withoutHidden(this.steps(), this.allAnswers()));
  readonly summary = computed(() => summaryRows(this.steps().slice(0, -1), this.answers()));
  private readonly errors = computed(() =>
    this.steps().map((step) => stepErrors(step, this.answers())),
  );
  /** The errors for the list at the top of the step. Empty until the user tries to continue. */
  readonly blockers = computed(() => (this.progress().attempted ? this.errors()[this.step()] : []));
  readonly pendingDraft = computed(() => {
    const draft = this.draft();
    const hasContent = draft && (draft.step > 0 || Object.keys(draft.answers).length > 0);
    return hasContent && !this.progress().draftDecided ? draft : null;
  });

  isComplete(step: number): boolean {
    return step < this.progress().furthest && this.errors()[step].length === 0;
  }

  /** The error to show at a field, only after the user left it or tried to continue. */
  errorOf(name: string): string | undefined {
    const { touched, attempted } = this.progress();
    return attempted || touched[name]
      ? this.errors()[this.step()].find((e) => e.name === name)?.error
      : undefined;
  }

  setAnswer(name: string, value: unknown): void {
    const linked = linkedAnswers(name, value, this.business());
    this.patch({ edits: { ...this.progress().edits, ...linked, [name]: value } });
    this.answersChange$.next(this.snapshot());
  }

  touch(name: string): void {
    if (!this.progress().touched[name]) {
      this.patch({ touched: { ...this.progress().touched, [name]: true } });
    }
  }

  /** Back is always free. Forward stops at the first step with an error. */
  goTo(target: number): void {
    const from = this.step();
    const invalid = this.errors().findIndex((e, i) => i >= from && i < target && e.length > 0);
    if (invalid >= 0) {
      this.stopAt(invalid);
    } else {
      this.open(target);
    }
  }

  submit(): void {
    const invalid = this.errors().findIndex((e) => e.length > 0);
    if (invalid >= 0) {
      this.stopAt(invalid);
      return;
    }
    const answers = this.answers();
    const names = this.steps().flatMap((step) => visibleFields(step, answers).map((f) => f.name));
    this.submitForm$.next({
      answers: Object.fromEntries(
        names.filter((name) => name in answers).map((name) => [name, answers[name]]),
      ),
      summary: this.summary(),
    });
  }

  resumeDraft(): void {
    const { answers, step } = this.pendingDraft()!;
    const open = Math.max(0, Math.min(step, this.steps().length - 1));
    this.patch({ ...START, edits: answers, step: open, furthest: open, draftDecided: true });
  }

  discardDraft(): void {
    this.patch({ draftDecided: true });
    this.discardDraft$.next();
  }

  private stopAt(step: number): void {
    this.open(step);
    this.patch({ attempted: true });
    toast.error('Some required fields need attention', {
      description: 'See the highlighted list at the top of the step to jump to each one.',
    });
  }

  private open(step: number): void {
    if (step === this.step()) {
      return;
    }
    const furthest = Math.max(this.progress().furthest, step);
    this.patch({ step, furthest, touched: {}, attempted: false });
    this.stepChange$.next(this.snapshot());
  }

  snapshot(): FormDraft {
    return { answers: this.entered(), step: this.step() };
  }

  private patch(change: Partial<Progress>): void {
    this.progress.update((p) => ({ ...p, ...change }));
  }
}
