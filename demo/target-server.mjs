// Fictional monitoring target for the local SentinelOps demo.
//
// Listens on 127.0.0.1 only (never on a network interface) and serves three made-up
// "services" so every SentinelOps feature can be exercised without touching a real system:
//
//   GET  /healthy             always 200
//   GET  /slow                200 after a random 250-900 ms delay (latency charts)
//   GET  /flaky               200 normally, 503 while the target is switched "down"
//   POST /control/down        make /flaky fail     (open an incident)
//   POST /control/up          make /flaky recover  (incident -> monitoring -> resolved)
//   GET  /control             current state
//
// Usage: node demo/target-server.mjs   (override the port with DEMO_TARGET_PORT)

import { createServer } from "node:http";

const port = Number(process.env.DEMO_TARGET_PORT ?? 8099);
let flakyDown = false;

const json = (res, status, body) => {
  res.writeHead(status, { "content-type": "application/json" });
  res.end(JSON.stringify(body));
};
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

createServer(async (req, res) => {
  const { pathname } = new URL(req.url ?? "/", "http://localhost");

  if (pathname === "/healthy") {
    await sleep(15 + Math.random() * 60);
    return json(res, 200, { status: "ok" });
  }
  if (pathname === "/slow") {
    await sleep(250 + Math.random() * 650);
    return json(res, 200, { status: "ok" });
  }
  if (pathname === "/flaky") {
    await sleep(20 + Math.random() * 80);
    return flakyDown ? json(res, 503, { status: "unavailable" }) : json(res, 200, { status: "ok" });
  }
  if (pathname === "/control" && req.method === "GET") {
    return json(res, 200, { flaky: flakyDown ? "down" : "up" });
  }
  if (pathname === "/control/down" || pathname === "/control/up") {
    if (req.method !== "POST") return json(res, 405, { error: "use POST" });
    flakyDown = pathname.endsWith("down");
    return json(res, 200, { flaky: flakyDown ? "down" : "up" });
  }
  return json(res, 404, { error: "not found" });
}).listen(port, "127.0.0.1", () => {
  console.log(`SentinelOps demo target on http://127.0.0.1:${port} (flaky: up)`);
});
