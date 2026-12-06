import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "던전 앤 볼 전적",
  description: "던전 앤 볼의 플레이 전적과 통계를 조회합니다.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="ko">
      <body>{children}</body>
    </html>
  );
}
