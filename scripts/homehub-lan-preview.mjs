import { existsSync, readFileSync } from "node:fs";
import { createServer, request } from "node:http";

const configFile = new URL("./homehub-lan-preview.local.json", import.meta.url);
if (!existsSync(configFile)) {
    console.error("Create scripts/homehub-lan-preview.local.json with the API origin as described in TESTING.md.");
    process.exit(1);
}
const { apiOrigin } = JSON.parse(readFileSync(configFile, "utf8"));
const api = new URL(apiOrigin);
const web = new URL("http://localhost:5113");
const port = 5114;
const previewHost = `localhost:${port}`;

createServer((incoming, outgoing) => {
    // Keep the configured host fixed, even for a path beginning with two slashes.
    const path = incoming.url || "/";
    const isApi = path.startsWith("/api/");
    if (incoming.headers.host !== previewHost || (isApi && incoming.headers["sec-fetch-site"] === "cross-site")) {
        outgoing.writeHead(403).end();
        return;
    }

    if (isApi && incoming.method !== "GET" && incoming.method !== "HEAD") {
        outgoing.writeHead(405, { Allow: "GET, HEAD" }).end("The LAN preview is read-only.");
        return;
    }

    const upstream = isApi ? api : web;
    const headers = isApi ? { accept: "application/json" } : { ...incoming.headers };
    headers.host = upstream.host;
    const proxy = request({
        hostname: upstream.hostname,
        port: upstream.port,
        path,
        method: incoming.method,
        headers
    }, response => {
        const responseHeaders = { ...response.headers };
        if (isApi) {
            delete responseHeaders["set-cookie"];
            responseHeaders["cache-control"] = "no-store";
        }
        outgoing.writeHead(response.statusCode, responseHeaders);
        response.pipe(outgoing);
    });

    proxy.setTimeout(10_000, () => proxy.destroy());
    proxy.on("error", () => {
        if (!outgoing.headersSent)
            outgoing.writeHead(502, { "content-type": "text/plain; charset=utf-8" });
        outgoing.end("HomeHub upstream did not respond.");
    });
    outgoing.on("close", () => proxy.destroy());
    incoming.pipe(proxy);
}).listen(port, "127.0.0.1", () => {
    console.log(`HomeHub LAN preview: http://${previewHost}/calendar`);
});
