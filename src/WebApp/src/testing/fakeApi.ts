import { vi } from "vitest";

export type Answer = { status: number; body?: unknown };

export const problem = (status: number, code: string, more: object = {}): Answer => ({ status, body: { status, code, ...more } });

export const loggedInAs = (userName: string, role: string): Answer => ({ status: 200, body: { userName, role } });

/**
 * Stands in for the wallet's API. Like the real one, it refuses a change without a fresh antiforgery token (TDR-018).
 * A list of answers is given one after another, and the last one is repeated. A promise is a wallet that takes its time.
 */
export function fakeApi(answers: Record<string, Answer | Promise<Answer> | Answer[]>) {
  const calls: { request: string; body: unknown; idempotencyKey?: string }[] = [];
  const asked = new Map<string, number>();
  let tokens = 0;
  let usedTokens = 0;

  vi.stubGlobal("fetch", async (address: string, init: RequestInit = {}) => {
    const method = init.method ?? "GET";
    const request = `${method} ${address}`;
    if (request === "GET /api/antiforgery") {
      tokens++;
      return toResponse({ status: 200, body: { token: `token-${tokens}` } });
    }

    const headers = new Headers(init.headers);
    calls.push({
      request,
      body: typeof init.body === "string" ? JSON.parse(init.body) : undefined,
      idempotencyKey: headers.get("Idempotency-Key") ?? undefined,
    });
    if (method !== "GET") {
      const isFresh = headers.get("RequestVerificationToken") === `token-${tokens}` && tokens > usedTokens;
      if (!isFresh) {
        return toResponse(problem(400, "invalid_antiforgery_token"));
      }
      usedTokens = tokens;
    }

    const answer = answers[request];
    if (answer === undefined) {
      throw new TypeError(`The fake API has no answer for ${request}.`);
    }
    if (!Array.isArray(answer)) {
      return toResponse(await answer);
    }
    const turn = asked.get(request) ?? 0;
    asked.set(request, turn + 1);
    return toResponse(answer[Math.min(turn, answer.length - 1)]);
  });

  return calls;
}

const toResponse = ({ status, body }: Answer) =>
  new Response(body === undefined ? null : JSON.stringify(body), { status });
