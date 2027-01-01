import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { ApiClientError, getStatisticsOverview } from "./api-client";
import { clearFeedbackLists, publicRead } from "./public-read";

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  clearFeedbackLists();
});

it("respects Retry-After on a plain-text 429 and reuses the successful read", async () => {
  const fetch = vi.fn()
    .mockResolvedValueOnce(new Response("Too Many Requests", { status: 429, headers: { "Retry-After": "12" } }))
    .mockResolvedValueOnce(Response.json({ success: true, data: { totalRuns: 7 } }));
  vi.stubGlobal("fetch", fetch);
  const retry = vi.fn();
  const read = () => publicRead("stats-test", getStatisticsOverview, new AbortController().signal, retry);
  const result = read();
  await vi.advanceTimersByTimeAsync(11999);
  expect(fetch).toHaveBeenCalledOnce();
  expect(retry).toHaveBeenCalledWith(expect.stringContaining("제한"));
  await vi.advanceTimersByTimeAsync(1);
  expect(await result).toEqual({ totalRuns: 7 });
  await read();
  expect(fetch).toHaveBeenCalledTimes(2);
  await vi.advanceTimersByTimeAsync(60000);
  fetch.mockResolvedValueOnce(Response.json({ success: true, data: { totalRuns: 8 } }));
  expect(await read()).toEqual({ totalRuns: 8 });
});

it("coalesces pending reads, separates filters and invalidates after a write", async () => {
  const load = vi.fn(async () => "list");
  const read = (key = "all") => publicRead("feedback:" + key, load, new AbortController().signal, vi.fn());
  await Promise.all([read(), read(), read("BUG")]);
  expect(load).toHaveBeenCalledTimes(2);
  await vi.advanceTimersByTimeAsync(15000);
  await read();
  clearFeedbackLists();
  await read();
  expect(load).toHaveBeenCalledTimes(4);
});

it("stops retrying on navigation or a permanent error", async () => {
  const controller = new AbortController();
  const load = vi.fn().mockRejectedValue(new ApiClientError("DOWN", "offline", 503));
  const result = publicRead("cancel", load, controller.signal, vi.fn());
  await vi.advanceTimersByTimeAsync(1);
  controller.abort();
  await expect(result).rejects.toMatchObject({ name: "AbortError" });
  expect(load).toHaveBeenCalledOnce();
  load.mockRejectedValue(new ApiClientError("BAD", "bad request", 400));
  await expect(publicRead("bad", load, new AbortController().signal, vi.fn())).rejects.toThrow("bad request");
  expect(load).toHaveBeenCalledTimes(2);
});

it("limits repeated failures to five retries", async () => {
  const load = vi.fn().mockRejectedValue(new ApiClientError("DOWN", "offline", 503));
  const check = expect(publicRead("down", load, new AbortController().signal, vi.fn())).rejects.toThrow("offline");
  await vi.runAllTimersAsync();
  await check;
  expect(load).toHaveBeenCalledTimes(6);
});
