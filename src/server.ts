import "./lib/error-capture";

import { ORIGIN_SECRET_HEADER, getOriginSecret } from "./lib/api/origin";
import { consumeLastCapturedError } from "./lib/error-capture";
import { renderErrorPage } from "./lib/error-page";

type ServerEntry = {
  fetch: (request: Request, env: unknown, ctx: unknown) => Promise<Response> | Response;
};

let serverEntryPromise: Promise<ServerEntry> | undefined;

async function getServerEntry(): Promise<ServerEntry> {
  if (!serverEntryPromise) {
    serverEntryPromise = import("@tanstack/react-start/server-entry").then(
      (m) => (m.default ?? m) as ServerEntry,
    );
  }
  return serverEntryPromise;
}

// h3 swallows in-handler throws into a normal 500 Response with body
// {"unhandled":true,"message":"HTTPError"} — try/catch alone never fires for those.
async function normalizeCatastrophicSsrResponse(response: Response): Promise<Response> {
  if (response.status < 500) return response;
  const contentType = response.headers.get("content-type") ?? "";
  if (!contentType.includes("application/json")) return response;

  const body = await response.clone().text();
  if (!isH3SwallowedErrorBody(body)) return response;

  console.error(consumeLastCapturedError() ?? new Error(`h3 swallowed SSR error: ${body}`));
  return new Response(renderErrorPage(), {
    status: 500,
    headers: { "content-type": "text/html; charset=utf-8" },
  });
}

function isH3SwallowedErrorBody(body: string): boolean {
  try {
    const payload = JSON.parse(body) as { unhandled?: unknown; message?: unknown };
    return payload.unhandled === true && payload.message === "HTTPError";
  } catch {
    return false;
  }
}

const API_PROXY_PATH = /^\/(api\/|realtime(\/|$))/;

// Forwards same-origin /api/* and /realtime (SignalR, including its WebSocket upgrade)
// to the API, with the origin secret attached when configured — see src/lib/api/origin.ts.
function proxyToApi(request: Request, url: URL): Promise<Response> {
  const apiOrigin =
    import.meta.env["VITE_SSR_API_BASE_URL"] ?? import.meta.env["VITE_API_BASE_URL"];
  if (!apiOrigin) {
    return Promise.resolve(new Response("API origin not configured", { status: 502 }));
  }

  const upstream = new URL(url.pathname + url.search, apiOrigin);
  const headers = new Headers(request.headers);
  headers.delete("cookie"); // session cookies belong to this origin, not the API
  const secret = getOriginSecret();
  if (secret) headers.set(ORIGIN_SECRET_HEADER, secret);

  return fetch(
    new Request(upstream, {
      method: request.method,
      headers,
      body: request.body,
      redirect: "manual",
    }),
  );
}

export default {
  async fetch(request: Request, env: unknown, ctx: unknown) {
    const url = new URL(request.url);
    if (API_PROXY_PATH.test(url.pathname)) {
      return proxyToApi(request, url);
    }

    try {
      const handler = await getServerEntry();
      const response = await handler.fetch(request, env, ctx);
      return await normalizeCatastrophicSsrResponse(response);
    } catch (error) {
      console.error(error);
      return new Response(renderErrorPage(), {
        status: 500,
        headers: { "content-type": "text/html; charset=utf-8" },
      });
    }
  },
};
