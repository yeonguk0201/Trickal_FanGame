import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="모든 교주의 기록" title="전체 통계" />
      <main className="page" aria-busy="true">
        <div className="panel"><WalkingLoader message="통계를 불러오는 중입니다…" /></div>
      </main>
    </>
  );
}
