import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { spawn } from "node:child_process";

const requestedPath = process.argv[2] || process.env.ZED_PREVIEW_ROOT;
const fallbackPath = path.join(process.cwd(), "video-tools", "motion", "index.html");
const inputPath = path.resolve(requestedPath || fallbackPath);
let root = inputPath;
try {
  if (!fs.statSync(inputPath).isDirectory()) root = path.dirname(inputPath);
} catch {
  root = path.dirname(inputPath);
}
const port = Number(process.env.ZED_PREVIEW_PORT ?? 4173);
const host = "127.0.0.1";
const selectionFile = path.resolve(
  process.env.ZED_SELECTION_FILE ?? path.join(process.cwd(), ".zed", "selected-element.json"),
);

const selectorScript = String.raw`<script>
(() => {
  const tip = document.createElement("div");
  tip.id = "__zed_selector_tip";
  tip.style.cssText = "position:fixed;z-index:2147483647;display:none;pointer-events:none;background:#17151f;color:#fff;border:1px solid #8b5cf6;border-radius:6px;padding:6px 8px;font:12px ui-monospace,SFMono-Regular,Consolas,monospace;box-shadow:0 4px 16px #0006;max-width:70vw";
  document.documentElement.appendChild(tip);
  let current = null;
  let previousOutline = "";
  const esc = (value) => window.CSS && CSS.escape ? CSS.escape(value) : value.replace(/[^a-zA-Z0-9_-]/g, "\\$&");
  const selectorFor = (element) => {
    if (!(element instanceof Element)) return "";
    if (element.id) return "#" + esc(element.id);
    const parts = [];
    let node = element;
    while (node && node.nodeType === 1 && node !== document.body) {
      let part = node.tagName.toLowerCase();
      if (node.classList.length) part += "." + Array.from(node.classList).slice(0, 2).map(esc).join(".");
      let index = 1;
      let sibling = node;
      while (sibling.previousElementSibling) {
        sibling = sibling.previousElementSibling;
        if (sibling.tagName === node.tagName) index++;
      }
      if (index > 1) part += ":nth-of-type(" + index + ")";
      parts.unshift(part);
      if (node.parentElement && node.parentElement.id) {
        parts.unshift("#" + esc(node.parentElement.id));
        break;
      }
      node = node.parentElement;
    }
    return parts.join(" > ");
  };
  const clear = () => {
    if (current) current.style.outline = previousOutline;
    current = null;
    tip.style.display = "none";
  };
  window.addEventListener("pointermove", (event) => {
    if (!event.altKey) return clear();
    const element = event.target instanceof Element ? event.target.closest("*") : null;
    if (!element || element.id === "__zed_selector_tip") return clear();
    if (element !== current) {
      if (current) current.style.outline = previousOutline;
      current = element;
      previousOutline = current.style.outline;
      current.style.outline = "2px solid #a78bfa";
    }
    const selector = selectorFor(current);
    tip.textContent = "Alt+klik: " + selector;
    tip.style.left = Math.min(event.clientX + 12, window.innerWidth - tip.offsetWidth - 12) + "px";
    tip.style.top = Math.min(event.clientY + 12, window.innerHeight - tip.offsetHeight - 12) + "px";
    tip.style.display = "block";
  }, true);
  window.addEventListener("click", async (event) => {
    if (!event.altKey || !current) return;
    event.preventDefault();
    event.stopPropagation();
    const selector = selectorFor(current);
    const payload = {
      selector,
      tag: current.tagName.toLowerCase(),
      id: current.id || null,
      classes: Array.from(current.classList),
      text: (current.innerText || "").trim().slice(0, 500),
      url: window.location.href,
      capturedAt: new Date().toISOString()
    };
    try { await navigator.clipboard.writeText(selector); } catch {}
    try { await fetch("/__zed_select", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) }); } catch {}
    tip.textContent = "Copied: " + selector;
    setTimeout(clear, 1200);
  }, true);
})();
</script>`;

const mime = {
  ".html": "text/html; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".svg": "image/svg+xml",
  ".glb": "model/gltf-binary",
};

const server = http.createServer((request, response) => {
  const requested = decodeURIComponent((request.url ?? "/").split("?")[0]);
  if (request.method === "POST" && requested === "/__zed_select") {
    let body = "";
    request.on("data", (chunk) => { body += chunk; });
    request.on("end", () => {
      try {
        fs.mkdirSync(path.dirname(selectionFile), { recursive: true });
        fs.writeFileSync(selectionFile, JSON.stringify(JSON.parse(body), null, 2), "utf8");
        response.writeHead(204);
        response.end();
      } catch {
        response.writeHead(400);
        response.end("Invalid selection");
      }
    });
    return;
  }
  const relative = requested === "/" ? "index.html" : requested.replace(/^\/+/, "");
  const file = path.resolve(root, relative);
  if (!file.startsWith(root + path.sep) && file !== root) {
    response.writeHead(403);
    response.end("Forbidden");
    return;
  }
  fs.stat(file, (statError, stats) => {
    const target = !statError && stats.isDirectory() ? path.join(file, "index.html") : file;
    fs.readFile(target, (readError, data) => {
      if (readError) {
        response.writeHead(readError.code === "ENOENT" ? 404 : 500);
        response.end(readError.code === "ENOENT" ? "Not found" : "Preview error");
        return;
      }
      response.writeHead(200, {
        "Content-Type": mime[path.extname(target).toLowerCase()] ?? "application/octet-stream",
        "Cache-Control": "no-store",
      });
      const content = path.extname(target).toLowerCase() === ".html"
        ? Buffer.from(data.toString("utf8").replace(/<\/body>/i, selectorScript + "</body>"))
        : data;
      response.end(content);
    });
  });
});

server.on("error", (error) => {
  if (error.code === "EADDRINUSE") {
    const url = `http://${host}:${port}/`;
    if (process.platform === "win32") {
      spawn("cmd.exe", ["/c", "start", "", url], { detached: true, stdio: "ignore" }).unref();
    }
    console.log(`Preview already running: ${url}`);
    process.exit(0);
  }
  throw error;
});

server.listen(port, host, () => {
  const url = `http://${host}:${port}/`;
  console.log(`Preview root: ${root}`);
  console.log(`Preview URL: ${url}`);
  if (process.platform === "win32") {
    spawn("cmd.exe", ["/c", "start", "", url], { detached: true, stdio: "ignore" }).unref();
  }
});

process.on("SIGINT", () => server.close(() => process.exit(0)));
process.on("SIGTERM", () => server.close(() => process.exit(0)));
