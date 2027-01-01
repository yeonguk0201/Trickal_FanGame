import { useEffect, useState } from "react";
import { ApiClientError, getErrorMessage } from "./api-client";

const cache = new Map<string, { expires: number; value: Promise<unknown> }>();

export function clearFeedbackLists() {
  for (const key of cache.keys()) if (key.startsWith("feedback:")) cache.delete(key);
}

// Share pending requests across mounts. An invalidated request cannot refill the cache.
function cached<T>(key: string, read: () => Promise<T>): Promise<T> {
  const hit = cache.get(key);
  if (hit && hit.expires > Date.now()) return hit.value as Promise<T>;
  if (cache.size >= 48) cache.delete(cache.keys().next().value!);
  const entry = { expires: Infinity, value: read() };
  cache.set(key, entry);
  entry.value.then(() => {
    entry.expires = Date.now() + (key.startsWith("feedback:") ? 15_000 : 60_000);
  }, () => {
    if (cache.get(key) === entry) cache.delete(key);
  });
  return entry.value;
}

const delays = [5_000, 10_000, 20_000, 30_000, 30_000];

export function transient(error: unknown): error is ApiClientError {
  return error instanceof ApiClientError &&
    ([0, 408, 429, 500, 502, 503, 504].includes(error.status) || error.code === "INVALID_RESPONSE");
}

function wait(ms: number, signal: AbortSignal) {
  return new Promise<void>((resolve) => {
    const finish = () => {
      clearTimeout(timer);
      signal.removeEventListener("abort", finish);
      resolve();
    };
    const timer = setTimeout(finish, ms);
    signal.addEventListener("abort", finish, { once: true });
  });
}

export async function publicRead<T>(
  key: string, read: () => Promise<T>, signal: AbortSignal, onRetry: (message: string) => void,
) {
  const deadline = Date.now() + 110_000;
  for (let i = 0; ; i++) {
    signal.throwIfAborted();
    try {
      return await cached(key, read);
    } catch (error) {
      if (signal.aborted || !transient(error) || i >= delays.length) throw error;
      const delay = Math.max(delays[i], error.retryAfterMs);
      if (Date.now() + delay > deadline) throw error;
      if (error.code === "WAKE_RATE_LIMITED") {
        onRetry("서버를 깨우는 요청이 일시적으로 제한됐어요. 잠시 후 자동으로 다시 시도할게요.");
      } else onRetry(error.status === 429
        ? "서버 요청이 일시적으로 제한됐어요. 잠시 후 자동으로 다시 시도할게요."
        : "서버가 깨어나는 중일 수 있어요. 잠시 후 자동으로 다시 시도할게요.");
      await wait(delay, signal);
    }
  }
}

export function usePublicRead<T>(
  load: (signal: AbortSignal, onRetry: (message: string) => void) => Promise<T>,
  initial?: T,
) {
  const [result, setResult] = useState<{ data?: T; error?: string }>({ data: initial });
  const [message, setMessage] = useState("");
  const [attempt, setAttempt] = useState(0);
  const loading = result.data === undefined && !result.error;
  useEffect(() => {
    if (!loading) return;
    const controller = new AbortController();
    const { signal } = controller;
    const timer = setTimeout(() => setMessage("서버가 깨어나는 중일 수 있어요. 잠시만 기다려 주세요."), 3000);
    load(signal, (text) => {
      clearTimeout(timer);
      if (!signal.aborted) setMessage(text);
    }).then(
      data => { if (!signal.aborted) setResult({ data }); },
      error => { if (!signal.aborted) setResult({ error: getErrorMessage(error) }); },
    );
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [load, loading, attempt]);
  const reload = async () => {
    setMessage("");
    setResult({});
    setAttempt(n => n + 1);
  };
  return { ...result, loading, message, reload };
}
