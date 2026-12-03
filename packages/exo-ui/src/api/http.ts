export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    /** The `error` code of a 400 or 409 body, such as `review-closed`. */
    readonly code: string | null = null,
  ) {
    super(message);
  }
}

async function errorFrom(response: Response, method: string, url: string): Promise<ApiError> {
  let code: string | null = null;
  let message = `${method} ${url} failed with ${response.status}`;
  try {
    const body = (await response.json()) as { error?: unknown; message?: unknown };
    if (typeof body.error === "string") code = body.error;
    if (typeof body.message === "string") message = body.message;
    else if (code !== null) message = `${message} (${code})`;
  } catch {
    // Bodies that are not JSON keep the generic message.
  }
  return new ApiError(response.status, message, code);
}

/** A same-origin request whose session cookie the tool's server checks; throws an ApiError when it is refused. */
export async function request(url: string, init?: RequestInit): Promise<Response> {
  const response = await fetch(url, { credentials: "same-origin", ...init });
  if (!response.ok) throw await errorFrom(response, init?.method ?? "GET", url);
  return response;
}

export async function getJson<T>(url: string): Promise<T> {
  const response = await request(url, { headers: { Accept: "application/json" } });
  return (await response.json()) as T;
}

export async function sendJson<T>(method: string, url: string, body?: unknown): Promise<T> {
  const response = await request(url, {
    method,
    headers: { Accept: "application/json", ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  return (response.status === 204 ? undefined : await response.json()) as T;
}

/** True when the server answers at all, used to tell a lost stream from a stopped tool. */
export async function serverAnswers(url: string): Promise<boolean> {
  try {
    await fetch(url, { credentials: "same-origin", headers: { Accept: "application/json" } });
    return true;
  } catch {
    return false;
  }
}
