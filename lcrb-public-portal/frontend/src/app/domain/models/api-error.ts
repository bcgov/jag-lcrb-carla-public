/** A failed API call. Status 0 means that no response came back. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly correlationId: string,
    /** The reason from the backend, written for the user. */
    readonly detail?: string,
    /** Field name to its messages, for a 400. */
    readonly fields: Record<string, string[]> = {},
  ) {
    super(`API call failed with status ${status} (${correlationId})`);
  }
}
