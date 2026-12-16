import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatNoticeDate } from "@/lib/notice-date";
import NoticeBody from "./notice-body";

describe("NoticeBody", () => {
  it("links http(s) addresses without the closing punctuation and keeps markup as text", () => {
    const { container } = render(
      <NoticeBody text={"받는 곳: https://example.com/game.\n<b>굵게</b> javascript:alert(1)"} />,
    );

    const link = screen.getByRole("link");
    expect(link.getAttribute("href")).toBe("https://example.com/game");
    expect(link.getAttribute("rel")).toBe("noopener noreferrer");
    expect(container.textContent).toBe("받는 곳: https://example.com/game.\n<b>굵게</b> javascript:alert(1)");
    expect(container.querySelector("b")).toBeNull();
  });
});

describe("formatNoticeDate", () => {
  it("uses Korean time", () => {
    expect(formatNoticeDate("2026-12-16T15:30:00.000Z")).toBe("2026.12.17");
  });
});
