/** The text to show the developer for a caught error. */
export const describeError = (error: unknown) => (error instanceof Error ? error.message : String(error));
