// Server-side only (optional reverse-proxy mode): how the frontend server reaches the API.
//
// When VITE_USE_RELATIVE_API=true the browser calls /api/* and /realtime on the frontend's
// own origin, and the frontend server forwards those requests (plus its own SSR fetches)
// to the API with X-Origin-Secret attached. If the API has ORIGIN_SECRET set it rejects
// requests without that header, so the API URL is useless on its own.

/** Header the API checks against its ORIGIN_SECRET env var. */
export const ORIGIN_SECRET_HEADER = "X-Origin-Secret";

/**
 * The ORIGIN_SECRET value from the server runtime environment (read from
 * globalThis.__env__ when the runtime provides it); undefined in the browser and in `vite dev`.
 */
export function getOriginSecret(): string | undefined {
  const env = (globalThis as { __env__?: Record<string, unknown> }).__env__;
  const secret = env?.["ORIGIN_SECRET"];
  return typeof secret === "string" && secret ? secret : undefined;
}
