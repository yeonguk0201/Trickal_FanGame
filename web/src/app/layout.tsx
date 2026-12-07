import type { Metadata } from "next";
import SiteHeader from "@/components/site-header";
import SiteFooter from "@/components/site-footer";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "던전 앤 볼", template: "%s · 던전 앤 볼" },
  description: "트릭컬 비공식 팬게임 던전 앤 볼. 게임 소개, 다운로드, 전적·랭킹·통계와 피드백.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="ko">
      <head>
        <link rel="preconnect" href="https://fastly.jsdelivr.net" crossOrigin="anonymous" />
      </head>
      <body>
        <SiteHeader />
        {children}
        <SiteFooter />
      </body>
    </html>
  );
}
