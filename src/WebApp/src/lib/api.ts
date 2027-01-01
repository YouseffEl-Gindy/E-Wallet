type Problem = { code: string; errors?: Record<string, string[]> };

/** The code when no answer of the wallet arrived. All the other codes are in TDR-018. */
const UNREACHABLE = "unreachable";

const messages: Record<string, string> = {
  [UNREACHABLE]: "The wallet can't be reached. Try again in a minute.",
  unauthorized: "Your session has ended. Log in again.",
  wrong_credentials: "These login details are wrong. Check them and try again.",
  account_locked: "Too many wrong passwords. Try again later.",
  branch_disabled: "This branch is disabled. Contact the admin.",
  phone_number_used: "This phone number already has a wallet. Log in instead.",
  national_id_used: "This national ID number already has a wallet.",
};

const fieldOfCode: Record<string, string> = {
  phone_number_used: "phoneNumber",
  national_id_used: "nationalId",
};

/** A refused request, or one that never arrived. */
export class ApiError extends Error {
  constructor(
    readonly code: string,
    private readonly errors: Record<string, string[]> = {},
  ) {
    super(code);
  }

  /** What is wrong with each field of the form, by its name in the API. */
  get fieldMessages(): Record<string, string> {
    const field = fieldOfCode[this.code];
    return field
      ? { [field]: messageOf(this) }
      : Object.fromEntries(Object.entries(this.errors).map(([name, texts]) => [name, texts.join(" ")]));
  }
}

/** What to tell the user. It depends on the code only, because the text of the API can change (TDR-018). */
export function messageOf(error: unknown): string {
  return (error instanceof ApiError && messages[error.code]) || "Something went wrong. Try again.";
}

export const isLoggedOut = (error: unknown): boolean => error instanceof ApiError && error.code === "unauthorized";

export const get = <T>(address: string): Promise<T> => send<T>(address);

/** Sends a change. Each one gets a new antiforgery token, because a token stops working after a login or a logout. */
export async function post<T = void>(address: string, body?: object): Promise<T> {
  const { token } = await send<{ token: string }>("/api/antiforgery");
  return send<T>(address, {
    method: "POST",
    headers: { "Content-Type": "application/json", RequestVerificationToken: token },
    body: body && JSON.stringify(body),
  });
}

async function send<T>(address: string, init?: RequestInit): Promise<T> {
  let status: number;
  let text: string;
  try {
    const answer = await fetch(address, init);
    status = answer.status;
    text = await answer.text();
  } catch {
    throw new ApiError(UNREACHABLE);
  }

  const body = readJson(text);
  if (status >= 200 && status < 300 && body !== null) {
    return body as T;
  }
  throw isProblem(body) ? new ApiError(body.code, body.errors) : new ApiError(UNREACHABLE);
}

/** Undefined for an empty answer, and null for one that isn't JSON, such as an error page of the host. */
function readJson(text: string): unknown {
  try {
    return text === "" ? undefined : JSON.parse(text);
  } catch {
    return null;
  }
}

const isProblem = (body: unknown): body is Problem =>
  typeof body === "object" && body !== null && "code" in body && typeof body.code === "string";
