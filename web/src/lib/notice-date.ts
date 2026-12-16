// Notice dates in Korean time, whatever zone the server renders in: 2026.12.17
const DATE = new Intl.DateTimeFormat("ko-KR", { timeZone: "Asia/Seoul", year: "numeric", month: "2-digit", day: "2-digit" });

export function formatNoticeDate(value: string): string {
  const parts = Object.fromEntries(DATE.formatToParts(new Date(value)).map((part) => [part.type, part.value]));
  return `${parts.year}.${parts.month}.${parts.day}`;
}
