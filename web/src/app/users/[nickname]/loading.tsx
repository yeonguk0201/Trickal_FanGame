import PageBanner from "@/components/page-banner";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="교주의 모험 기록" title="불러오는 중…" />
      <main className="page" aria-busy="true">
        <p className="panel empty" role="status">사용자 기록을 불러오는 중입니다…</p>
      </main>
    </>
  );
}
