import PageBanner from "@/components/page-banner";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="교주의 모험 기록" title="전적 검색" />
      <main className="page" aria-busy="true">
        <p className="panel empty" role="status">검색 결과를 불러오는 중입니다…</p>
      </main>
    </>
  );
}
