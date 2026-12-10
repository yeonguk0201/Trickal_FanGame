import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="교주의 모험 기록" title="전적 검색" />
      <main className="page" aria-busy="true">
        <div className="panel"><WalkingLoader message="검색 결과를 불러오는 중입니다…" /></div>
      </main>
    </>
  );
}
