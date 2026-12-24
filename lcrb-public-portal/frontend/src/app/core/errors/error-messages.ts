// All text that the user sees when an API call fails.
import type { ApiError } from '@domain/models/api-error';

interface ErrorMessage {
  title: string;
  text: string;
}

const UNAVAILABLE: ErrorMessage = {
  title: 'The service is not available',
  text: 'Try again in a few minutes. If you saved a change, check that it is there before you save again.',
};

const OTHER: ErrorMessage = {
  title: 'Something went wrong',
  text: 'We could not complete your request. Try again later. If it continues, contact support and give them the reference ID.',
};

const MESSAGES: Record<number, ErrorMessage> = {
  0: {
    title: 'We could not connect',
    text: 'Check your internet connection. If you saved a change, check that it is there before you save again.',
  },
  400: {
    title: 'Some information is not valid',
    text: 'Correct the information and try again.',
  },
  401: { title: 'Your session ended', text: 'Sign in to continue.' },
  403: {
    title: 'You do not have access',
    text: 'You do not have permission to do this.',
  },
  404: {
    title: 'We could not find this item',
    text: 'It may have been removed, or the link may be wrong.',
  },
  409: {
    title: 'This item changed',
    text: 'The information changed after you opened it. Load the page again.',
  },
  502: UNAVAILABLE,
  503: UNAVAILABLE,
  504: UNAVAILABLE,
};

const SHOWS_REASON = [403, 404, 409];

export function errorMessage(error: ApiError): ErrorMessage {
  const message = MESSAGES[error.status] ?? OTHER;
  return error.detail && SHOWS_REASON.includes(error.status)
    ? { ...message, text: error.detail }
    : message;
}
