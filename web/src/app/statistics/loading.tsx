import PageBanner from "@/components/page-banner";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="모든 교주의 기록" title="전체 통계" />
      <main className="page" aria-busy="true">
        <p className="panel empty" role="status">통계를 불러오는 중입니다…</p>
      </main>
    </>
  );
}
