import type { Metadata } from "next";
import Link from "next/link";
import PageBanner from "@/components/page-banner";

export const metadata: Metadata = { title: "피드백" };

// Placeholder until the feedback board (docs/38 Site-3) lands.
export default function FeedbackPage() {
  return (
    <>
      <PageBanner ribbon="공개 베타 피드백" title="피드백 게시판" description="버그 제보, 밸런스 의견, 하고 싶은 말 무엇이든 남길 수 있는 게시판을 준비하고 있어요." />
      <main className="page">
        <section className="panel empty" style={{ padding: "40px 20px" }}>
          <h2 className="section-title sm">곧 열려요</h2>
          <p>로그인 없이 글을 쓰고, 공개·비공개를 고를 수 있는 게시판이 공개 베타와 함께 열립니다.</p>
          <p style={{ marginTop: 14 }}><Link className="more-link" href="/download#guide">그동안 플레이 가이드 보기 →</Link></p>
        </section>
      </main>
    </>
  );
}
