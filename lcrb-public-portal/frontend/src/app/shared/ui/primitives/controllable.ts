// Controlled or uncontrolled state: a bound value wins and a user action only emits; without a binding the component keeps its own state.
// A value bound to undefined looks the same as no binding. To refuse a choice, bind an empty string.
import { ApplicationRef, computed, inject, linkedSignal, type Signal } from '@angular/core';

export function controllable<T>(
  prop: Signal<T | undefined>,
  defaultProp: Signal<T>,
  onChange: (value: T) => void,
) {
  // Each change of the binding drops the own state, so a page can also clear the value.
  const own = linkedSignal<T | undefined, { value: T } | null>({
    source: prop,
    computation: () => null,
  });
  const value = computed<T>(() => {
    const bound = prop();
    if (bound !== undefined) {
      return bound;
    }
    return own()?.value ?? defaultProp();
  });
  const set = (next: T): void => {
    const previous = value();
    if (prop() === undefined) {
      own.set({ value: next });
    }
    if (next !== previous) {
      onChange(next);
    }
  };
  return { value, set };
}

/** Renders at once after a click, so the DOM state is correct when the click handler returns. */
export function injectFlushSync(): () => void {
  const app = inject(ApplicationRef);
  let flushing = false;
  return () => {
    if (flushing) {
      return;
    }
    flushing = true;
    try {
      app.tick();
    } catch {
      // A click dispatched during a render: the scheduled render picks it up.
    } finally {
      flushing = false;
    }
  };
}
