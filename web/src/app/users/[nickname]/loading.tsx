import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="교주의 모험 기록" title="불러오는 중…" />
      <main className="page" aria-busy="true">
        <div className="panel"><WalkingLoader message="사용자 기록을 불러오는 중입니다…" /></div>
      </main>
    </>
  );
}
