// Throwaway wide-window capture for repl verification (resizes the headless
// window, evaluates arbitrary JS before the shot, closes the tab after).
// usage: deno run --allow-net --allow-write --allow-read spike/repl_shot.ts <url> <outPng> <js|-> [waitMs]
const url = Deno.args[0];
const out = Deno.args[1];
const js = Deno.args[2] ?? "-";
const waitMs = Number(Deno.args[3] ?? 2500);
const port = 9333;

async function newTab(): Promise<string> {
  for (let i = 0; i < 10; i++) {
    try {
      const r = await fetch(`http://127.0.0.1:${port}/json/new?${encodeURIComponent(url)}`, { method: "PUT" });
      if (r.ok) return (await r.json()).webSocketDebuggerUrl;
    } catch { await new Promise((r) => setTimeout(r, 500)); }
  }
  throw new Error("chrome devtools not reachable");
}

const ws = new WebSocket(await newTab());
await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
let idc = 0;
const waits = new Map<number, (v: any) => void>();
ws.onmessage = (ev) => {
  const m = JSON.parse(ev.data);
  if (m.id && waits.has(m.id)) waits.get(m.id)!(m);
};
const send = (method: string, params = {}) =>
  new Promise<any>((res) => { const id = ++idc; waits.set(id, res); ws.send(JSON.stringify({ id, method, params })); });

await send("Page.enable");
await send("Browser.getWindowForTarget").then(async (w) => {
  const id = w.result.windowId;
  await send("Browser.setWindowBounds", { windowId: id, bounds: { width: 1500, height: 1000, windowState: "normal" } });
});
await new Promise((r) => setTimeout(r, waitMs));
if (js !== "-") {
  const r = await send("Runtime.evaluate", { expression: js, returnByValue: true });
  console.log("eval:", JSON.stringify(r?.result?.value ?? r, null, 1));
}
await new Promise((r) => setTimeout(r, 700));
const shot = await send("Page.captureScreenshot", { format: "png", captureBeyondViewport: true });
await Deno.writeFile(out, Uint8Array.from(atob(shot.result.data), (c) => c.charCodeAt(0)));
const list = await fetch(`http://127.0.0.1:${port}/json/list`);
const tabs = await list.json();
const tab = tabs.find((t: any) => t.webSocketDebuggerUrl && t.url === url);
if (tab) await fetch(`http://127.0.0.1:${port}/json/close/${tab.id}`);
ws.close();
console.log("shot:", out);
