import { act, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { clearFeedbackLists } from "@/lib/public-read";
import FeedbackBoard from "./feedback-board";

afterEach(() => {
  clearFeedbackLists();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

it("shows a slow start, explains a wake limit, then restores the board automatically", async () => {
  vi.useFakeTimers();
  let respond!: (response: Response) => void;
  const fetch = vi.fn()
    .mockImplementationOnce(() => new Promise<Response>(resolve => { respond = resolve; }))
    .mockResolvedValueOnce(Response.json({ success: true, data: [], meta: { total: 0 } }));
  vi.stubGlobal("fetch", fetch);
  render(<FeedbackBoard kind={null} page={1} prefill={{}} />);
  await act(() => vi.advanceTimersByTimeAsync(3000));
  expect(screen.getByText(/깨어나는 중/)).toBeInTheDocument();
  await act(async () => {
    respond(Response.json({ success: false, error: { code: "WAKE_RATE_LIMITED" } }, { status: 429 }));
  });
  expect(screen.getByText(/서버를 깨우는 요청/)).toBeInTheDocument();
  await act(() => vi.advanceTimersByTimeAsync(5000));
  expect(screen.getByText(/첫 피드백/)).toBeInTheDocument();
  expect(fetch).toHaveBeenCalledTimes(2);
});
