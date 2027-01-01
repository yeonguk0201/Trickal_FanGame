// @vitest-environment node
import { afterEach, expect, it, vi } from "vitest";
import { GET } from "./route";

afterEach(() => { vi.unstubAllGlobals(); });

function get(path: string, search = "") {
  return GET(new Request("https://example.org/api/public/" + path + search), {
    params: Promise.resolve({ path: path.split("/") }),
  });
}

it("preserves Render's wake limit and avoids caching failures", async () => {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("Too Many Requests", {
    status: 429, headers: { "x-render-routing": "hibernate-rate-limited", "Retry-After": "30" },
  })));
  const response = await get("statistics");
  expect(response.status).toBe(429);
  expect(response.headers.get("retry-after")).toBe("30");
  expect(response.headers.get("cache-control")).toBe("no-store");
  expect((await response.json()).error.code).toBe("WAKE_RATE_LIMITED");
});

it("shares only public statistics and excludes private routes", async () => {
  const fetch = vi.fn()
    .mockResolvedValueOnce(Response.json({ success: true, data: [] }))
    .mockResolvedValueOnce(Response.json({ success: true, data: [], meta: { total: 0 } }));
  vi.stubGlobal("fetch", fetch);
  expect((await get("statistics/items")).headers.get("cache-control")).toContain("s-maxage=60");
  const list = await get("feedback", "?kind=BUG&page=1&limit=15");
  expect(list.headers.get("cache-control")).toBe("no-store");
  expect(await list.json()).toEqual({ success: true, data: [], meta: { total: 0 } });
  expect((await get("admin/feedback")).status).toBe(404);
  expect(fetch).toHaveBeenCalledTimes(2);
});
