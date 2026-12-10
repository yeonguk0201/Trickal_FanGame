import PageBanner from "@/components/page-banner";
import WalkingLoader from "@/components/walking-loader";

export default function Loading() {
  return (
    <>
      <PageBanner ribbon="모험 상세" title="불러오는 중…" />
      <main className="page" aria-busy="true">
        <div className="panel"><WalkingLoader message="모험 상세를 불러오는 중입니다…" /></div>
      </main>
    </>
  );
}
